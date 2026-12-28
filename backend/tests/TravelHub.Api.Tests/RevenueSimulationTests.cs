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
}
