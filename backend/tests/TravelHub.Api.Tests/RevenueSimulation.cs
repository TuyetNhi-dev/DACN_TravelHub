using TravelHub.Api.Features.RevenueManagement;

namespace TravelHub.Api.Tests;

/// <summary>When guests of each class ask for a seat over the selling period, scaled to [0, 1).</summary>
public enum ArrivalOrder
{
    /// <summary>The textbook assumption: each class arrives uniformly in its own slice, cheapest first: with three
    /// classes the cheapest in [0, ⅓), the middle one in [⅓, ⅔), the dearest in [⅔, 1).</summary>
    LowBeforeHigh,
    /// <summary>Every class arrives uniformly over the whole period, to see how the plans hold when the textbook
    /// assumption fails.</summary>
    Interleaved,
}

public enum RevenuePolicy { Fcfs, Littlewood, EmsrB, EmsrBReoptimized, Hindsight }

/// <param name="Forecast">The classes as the policies see them (dearest first).</param>
/// <param name="ErrorFactor">True demand spread = forecast σ × this: 1 means the forecast spread is right.</param>
/// <param name="Checkpoints">K: how many times, evenly spaced from the opening of sales, the re-optimised EMSR-b
/// recomputes its plan.</param>
public sealed record RevenueScenario(string Group, string Name, int Seats, IReadOnlyList<FareClass> Forecast,
    double ErrorFactor, ArrivalOrder Order, int Seed, int Checkpoints = RevenueSimulation.DefaultCheckpoints);

/// <summary>One guest: when they ask (0 = sales open, 1 = sales close) and the class they ask for.</summary>
public readonly record struct Arrival(double Time, int FareClass);

/// <summary>Revenue, seats sold and dearest-fare guests turned away in each iteration of one policy. The plan is
/// the one set when sales open (re-optimised EMSR-b changes it later).</summary>
public sealed record PolicyRuns(RevenuePolicy Policy, ProtectionPlan? Plan, double[] Revenue, int[] Sold,
    int[] HighSpill);

/// <summary>
/// Monte Carlo of one departure: each iteration draws whole-guest demand per class, D = max(0, round(N(μ, kσ))),
/// and an arrival time per guest; every policy sells the same guests in the same order (common random numbers),
/// so their differences are paired. Hindsight knows the demand and fills the dearest classes first: the upper bound.
/// </summary>
public static class RevenueSimulation
{
    public const int DefaultCheckpoints = 10;

    public static IReadOnlyList<PolicyRuns> Run(RevenueScenario scenario, int iterations)
    {
        var plans = Plans(scenario);
        var runs = plans.Select(p => new PolicyRuns(p.Key, p.Value, new double[iterations], new int[iterations],
            new int[iterations])).ToList();
        var random = new Random(scenario.Seed);
        for (var i = 0; i < iterations; i++)
        {
            var demand = DrawDemand(scenario, random);
            var arrivals = Arrivals(demand, scenario.Order, random);
            var classes = arrivals.Select(a => a.FareClass).ToArray();
            foreach (var run in runs)
                (run.Revenue[i], run.Sold[i], run.HighSpill[i]) = run.Policy switch
                {
                    RevenuePolicy.Hindsight => Hindsight(scenario.Seats, scenario.Forecast, demand),
                    RevenuePolicy.EmsrBReoptimized => SellReoptimized(scenario.Forecast, scenario.Seats, arrivals,
                        scenario.Checkpoints),
                    _ => Sell(run.Plan!, scenario.Forecast, classes),
                };
        }
        return runs;
    }

    /// <summary>FCFS protects nothing; Littlewood protects the top class against all others with the two dearest
    /// fares only; both EMSR-b policies open with the same plan; hindsight needs no plan.</summary>
    public static Dictionary<RevenuePolicy, ProtectionPlan?> Plans(RevenueScenario scenario)
    {
        var classes = scenario.Forecast;
        var lower = classes.Count - 1;
        var top = lower == 0 ? 0 : Littlewood.ProtectionLevel(classes[0], classes[1].Price, scenario.Seats);
        var emsrB = EmsrB.Optimize(classes, scenario.Seats);
        return new()
        {
            [RevenuePolicy.Fcfs] = new ProtectionPlan(scenario.Seats, new int[lower]),
            [RevenuePolicy.Littlewood] = new ProtectionPlan(scenario.Seats, Enumerable.Repeat(top, lower).ToArray()),
            [RevenuePolicy.EmsrB] = emsrB,
            [RevenuePolicy.EmsrBReoptimized] = emsrB,
            [RevenuePolicy.Hindsight] = null,
        };
    }

    public static (double Revenue, int Sold, int HighSpill) Sell(ProtectionPlan plan, IReadOnlyList<FareClass> classes,
        IReadOnlyList<int> arrivals)
    {
        var seatsLeft = plan.Capacity;
        double revenue = 0;
        var spill = 0;
        foreach (var fareClass in arrivals)
        {
            if (plan.Accepts(fareClass, seatsLeft))
            {
                seatsLeft--;
                revenue += (double)classes[fareClass].Price;
            }
            else if (fareClass == 0) spill++;
        }
        return (revenue, plan.Capacity - seatsLeft, spill);
    }

    /// <summary>EMSR-b recomputed at each checkpoint k/K that a guest has reached, from the seats left and the
    /// demand still to come per class: forecast minus the guests of that class who have already asked (sold or
    /// not), never below zero. With K = 1 the only checkpoint is the opening, so it is the static EMSR-b.</summary>
    public static (double Revenue, int Sold, int HighSpill) SellReoptimized(IReadOnlyList<FareClass> classes,
        int seats, IReadOnlyList<Arrival> arrivals, int checkpoints)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(checkpoints);
        var arrived = new int[classes.Count];
        var seatsLeft = seats;
        double revenue = 0;
        int spill = 0, reached = 0;
        var plan = EmsrB.Optimize(classes, seats);
        foreach (var arrival in arrivals)
        {
            var due = Math.Min(checkpoints, (int)Math.Floor(arrival.Time * checkpoints) + 1);
            if (due > reached)
            {
                plan = EmsrB.Optimize(Remaining(classes, arrived), seatsLeft);
                reached = due;
            }
            arrived[arrival.FareClass]++;
            if (plan.Accepts(arrival.FareClass, seatsLeft))
            {
                seatsLeft--;
                revenue += (double)classes[arrival.FareClass].Price;
            }
            else if (arrival.FareClass == 0) spill++;
        }
        return (revenue, seats - seatsLeft, spill);
    }

    /// <summary>μ' = max(0, μ − arrived); the spread shrinks with the mean, σ' = σ·√(μ'/μ), as for the class split.
    /// </summary>
    public static FareClass[] Remaining(IReadOnlyList<FareClass> classes, IReadOnlyList<int> arrived) =>
        classes.Select((c, j) =>
        {
            var mean = Math.Max(0, c.MeanDemand - arrived[j]);
            var sd = c.MeanDemand > 0 ? c.DemandStdDev * Math.Sqrt(mean / c.MeanDemand) : 0;
            return c with { MeanDemand = mean, DemandStdDev = sd };
        }).ToArray();

    public static (double Revenue, int Sold, int HighSpill) Hindsight(int seats, IReadOnlyList<FareClass> classes,
        IReadOnlyList<int> demand)
    {
        var seatsLeft = seats;
        double revenue = 0;
        for (var j = 0; j < classes.Count; j++)
        {
            var taken = Math.Min(demand[j], seatsLeft);
            seatsLeft -= taken;
            revenue += taken * (double)classes[j].Price;
        }
        return (revenue, seats - seatsLeft, Math.Max(0, demand[0] - seats));
    }

    private static int[] DrawDemand(RevenueScenario scenario, Random random) => scenario.Forecast
        .Select(c => Math.Max(0, (int)Math.Round(c.MeanDemand + scenario.ErrorFactor * c.DemandStdDev
            * StandardNormal(random), MidpointRounding.AwayFromZero))).ToArray();

    /// <summary>Every guest with a time drawn from their class's arrival curve (<see cref="ArrivalOrder"/>), in the
    /// order they ask.</summary>
    private static Arrival[] Arrivals(int[] demand, ArrivalOrder order, Random random)
    {
        var n = demand.Length;
        var guests = new List<Arrival>(demand.Sum());
        for (var j = n - 1; j >= 0; j--)
            for (var g = 0; g < demand[j]; g++)
            {
                var u = random.NextDouble();
                guests.Add(new(order == ArrivalOrder.LowBeforeHigh ? (n - 1 - j + u) / n : u, j));
            }
        return guests.OrderBy(a => a.Time).ToArray();
    }

    /// <summary>Box–Muller; one draw per call keeps the stream easy to replay from the seed.</summary>
    private static double StandardNormal(Random random) =>
        Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());
}
