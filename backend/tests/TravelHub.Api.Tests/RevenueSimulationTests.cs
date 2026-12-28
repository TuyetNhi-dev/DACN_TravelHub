using TravelHub.Api.Features.RevenueManagement;

namespace TravelHub.Api.Tests;

public sealed class RevenueSimulationTests
{
    private static readonly FareClass[] Classes =
        [new("cao", 1000m, 30, 9), new("vừa", 850m, 40, 10), new("thấp", 700m, 30, 9)];

    private static RevenueScenario Scenario(ArrivalOrder order, int seats = 60) =>
        new("test", "t", seats, Classes, 1, order, 7);

    [Fact]
    public void The_same_seed_gives_the_same_result()
    {
        var first = RevenueSimulation.Run(Scenario(ArrivalOrder.Interleaved), 200);
        var again = RevenueSimulation.Run(Scenario(ArrivalOrder.Interleaved), 200);
        Assert.Equal(first.Select(r => r.Revenue.Sum()), again.Select(r => r.Revenue.Sum()));
    }

    [Theory]
    [InlineData(ArrivalOrder.LowBeforeHigh)]
    [InlineData(ArrivalOrder.Interleaved)]
    public void Hindsight_bounds_every_policy_in_every_iteration(ArrivalOrder order)
    {
        var runs = RevenueSimulation.Run(Scenario(order), 500);
        var bound = runs.Single(r => r.Policy == RevenuePolicy.Hindsight).Revenue;
        Assert.All(runs, r => Assert.All(r.Revenue.Select((v, i) => (v, i)), x => Assert.True(x.v <= bound[x.i])));
        Assert.All(runs, r => Assert.All(r.Sold, s => Assert.InRange(s, 0, 60)));
    }

    [Fact]
    public void Fcfs_sells_to_whoever_comes_first_and_protection_keeps_seats()
    {
        var arrivals = new[] { 2, 2, 2, 0, 0 };
        // FCFS: three cheap guests take every seat and both dearest-fare guests are turned away.
        Assert.Equal((2100.0, 3, 2), RevenueSimulation.Sell(new ProtectionPlan(3, [0, 0]), Classes, arrivals));
        // Two seats kept: one cheap guest, then both dearest-fare guests.
        Assert.Equal((2700.0, 3, 0), RevenueSimulation.Sell(new ProtectionPlan(3, [2, 2]), Classes, arrivals));
        Assert.Equal((2700.0, 3, 0), RevenueSimulation.Hindsight(3, Classes, [2, 0, 3]));
    }

    [Fact]
    public void With_plenty_of_seats_every_policy_earns_the_same()
    {
        var metrics = PolicyMetrics.For(Scenario(ArrivalOrder.LowBeforeHigh, 400),
            RevenueSimulation.Run(Scenario(ArrivalOrder.LowBeforeHigh, 400), 300));
        Assert.All(metrics, m => Assert.Equal(0, m.UpliftVsFcfs.Mean, 9));
    }

    [Theory]
    [InlineData(ArrivalOrder.LowBeforeHigh)]
    [InlineData(ArrivalOrder.Interleaved)]
    public void Reoptimizing_once_is_the_static_emsr_b_in_every_iteration(ArrivalOrder order)
    {
        var scenario = Scenario(order) with { Checkpoints = 1 };
        var runs = RevenueSimulation.Run(scenario, 2_000);
        var once = runs.Single(r => r.Policy == RevenuePolicy.EmsrBReoptimized);
        var fixedPlan = runs.Single(r => r.Policy == RevenuePolicy.EmsrB);
        Assert.Equal(fixedPlan.Revenue, once.Revenue);
        Assert.Equal(fixedPlan.Sold, once.Sold);
        Assert.Equal(fixedPlan.HighSpill, once.HighSpill);
    }

    [Fact]
    public void Reoptimizing_releases_the_seats_kept_for_guests_who_have_already_come()
    {
        // Two dearest-fare guests are expected (σ = 0) and come first: the static plan still keeps 2 seats for them.
        FareClass[] classes = [new("cao", 1000m, 2, 0), new("thấp", 500m, 10, 0)];
        Arrival[] arrivals = [new(0.05, 0), new(0.08, 0), new(0.15, 1), new(0.25, 1), new(0.35, 1)];
        Assert.Equal((2000.0, 2, 0), RevenueSimulation.Sell(EmsrB.Optimize(classes, 3), classes,
            arrivals.Select(a => a.FareClass).ToArray()));
        Assert.Equal((2500.0, 3, 0), RevenueSimulation.SellReoptimized(classes, 3, arrivals, 10));
        Assert.Equal((2000.0, 2, 0), RevenueSimulation.SellReoptimized(classes, 3, arrivals, 1));
    }

    [Fact]
    public void Remaining_demand_never_goes_below_zero_and_its_spread_shrinks_with_it()
    {
        var left = RevenueSimulation.Remaining(Classes, [12, 50, 0]);
        Assert.Equal([18, 0, 30], left.Select(c => c.MeanDemand));
        Assert.Equal(9 * Math.Sqrt(18.0 / 30), left[0].DemandStdDev, 9);
        Assert.Equal(0, left[1].DemandStdDev);
    }
}
