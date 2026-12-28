using TravelHub.Api.Features.RevenueManagement;

namespace TravelHub.Api.Tests;

public enum ArrivalOrder
{
    /// <summary>The textbook assumption: every guest of the cheapest class first, the dearest class last.</summary>
    LowBeforeHigh,
    /// <summary>All guests in a random order, to see how the plans hold when the assumption fails.</summary>
    Interleaved,
}

public enum RevenuePolicy { Fcfs, Littlewood, EmsrB, Hindsight }

/// <param name="Forecast">The classes as the policies see them (dearest first).</param>
/// <param name="ErrorFactor">True demand spread = forecast σ × this: 1 means the forecast spread is right.</param>
public sealed record RevenueScenario(string Group, string Name, int Seats, IReadOnlyList<FareClass> Forecast,
    double ErrorFactor, ArrivalOrder Order, int Seed);

/// <summary>Revenue, seats sold and dearest-fare guests turned away in each iteration of one policy.</summary>
public sealed record PolicyRuns(RevenuePolicy Policy, ProtectionPlan? Plan, double[] Revenue, int[] Sold,
    int[] HighSpill);

/// <summary>
/// Monte Carlo of one departure: each iteration draws whole-guest demand per class, D = max(0, round(N(μ, kσ))),
/// and every policy sells the same guests in the same order (common random numbers), so their differences are
/// paired. Hindsight knows the demand and fills the dearest classes first: the upper bound.
/// </summary>
public static class RevenueSimulation
{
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
            foreach (var run in runs)
                (run.Revenue[i], run.Sold[i], run.HighSpill[i]) = run.Plan is { } plan
                    ? Sell(plan, scenario.Forecast, arrivals)
                    : Hindsight(scenario.Seats, scenario.Forecast, demand);
        }
        return runs;
    }

    /// <summary>FCFS protects nothing; Littlewood protects the top class against all others with the two dearest
    /// fares only; hindsight needs no plan.</summary>
    public static Dictionary<RevenuePolicy, ProtectionPlan?> Plans(RevenueScenario scenario)
    {
        var classes = scenario.Forecast;
        var lower = classes.Count - 1;
        var top = lower == 0 ? 0 : Littlewood.ProtectionLevel(classes[0], classes[1].Price, scenario.Seats);
        return new()
        {
            [RevenuePolicy.Fcfs] = new ProtectionPlan(scenario.Seats, new int[lower]),
            [RevenuePolicy.Littlewood] = new ProtectionPlan(scenario.Seats, Enumerable.Repeat(top, lower).ToArray()),
            [RevenuePolicy.EmsrB] = EmsrB.Optimize(classes, scenario.Seats),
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

    /// <summary>The class index of each guest in the order they ask for a seat.</summary>
    private static int[] Arrivals(int[] demand, ArrivalOrder order, Random random)
    {
        var guests = Enumerable.Range(0, demand.Length).Reverse()
            .SelectMany(j => Enumerable.Repeat(j, demand[j])).ToArray();
        if (order == ArrivalOrder.Interleaved) random.Shuffle(guests);
        return guests;
    }

    /// <summary>Box–Muller; one draw per call keeps the stream easy to replay from the seed.</summary>
    private static double StandardNormal(Random random) =>
        Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());
}
