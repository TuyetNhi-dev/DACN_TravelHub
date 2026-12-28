using TravelHub.Api.Features.RevenueManagement;

namespace TravelHub.Api.Tests;

public sealed class FarePlannerTests
{
    private static readonly DateOnly Today = new(2027, 1, 1);
    private static readonly RevenueManagementOptions Options = new();

    private static readonly DepartureFareClass[] Classes =
    [
        new(FareClassCodes.Standard, 0, 1m, null, 0),
        new("saver", 1, 0.85m, 14, 0),
        new("super_saver", 2, 0.70m, 30, 0),
    ];

    private static IReadOnlyList<ClassPlan> Plan(DemandOutlook? outlook, int seatsLeft, int daysBefore,
        Dictionary<string, int>? sold = null) =>
        FarePlanner.Plan(Classes, outlook, sold ?? [], seatsLeft, Today.AddDays(daysBefore), Today, Options.ShareOf);

    [Fact]
    public void Plan_is_emsr_b_on_the_demand_still_to_come_of_each_class()
    {
        var outlook = new DemandOutlook(40, 30, 50);
        var plan = Plan(outlook, 30, 40, new() { ["standard"] = 2, ["saver"] = 6 });
        var sd = 20 / (2 * FarePlanner.BandZ);
        FareClass[] expected =
        [
            new("standard", 1m, 12 - 2, sd * Math.Sqrt(0.3) * Math.Sqrt(10.0 / 12)),
            new("saver", 0.85m, 16 - 6, sd * Math.Sqrt(0.4) * Math.Sqrt(10.0 / 16)),
            new("super_saver", 0.70m, 12, sd * Math.Sqrt(0.3)),
        ];
        var levels = EmsrB.Optimize(expected, 30).ProtectionLevels;
        Assert.Equal([0, levels[0], levels[1]], plan.Select(p => p.ProtectionLevel));
        Assert.Equal([10.0, 10.0, 12.0], plan.Select(p => p.ForecastDemand!.Value));
        Assert.True(levels[1] > 0);
    }

    [Fact]
    public void Classes_past_their_last_purchase_day_are_left_out_and_keep_their_result()
    {
        var plan = Plan(new DemandOutlook(40, 30, 50), 30, 20);
        Assert.Equal(["standard", "saver"], plan.Select(p => p.Code));
    }

    [Fact]
    public void Without_a_forecast_nothing_is_protected()
    {
        Assert.All(Plan(null, 30, 40), p => Assert.Equal(0, p.ProtectionLevel));
        Assert.All(Plan(null, 30, 40), p => Assert.Null(p.ForecastDemand));
    }

    [Fact]
    public void Protection_stays_within_the_seats_left()
    {
        var plan = Plan(new DemandOutlook(200, 180, 220), 5, 40);
        Assert.All(plan, p => Assert.InRange(p.ProtectionLevel, 0, 5));
        Assert.Equal(5, plan[2].ProtectionLevel);
        Assert.Equal(["standard"], Plan(new DemandOutlook(40, 30, 50), 0, 0).Select(p => p.Code));
    }

    /// <summary>The two demo departures of scripts/demo/fare-class-demo.sh write these levels: keep them in step.
    /// </summary>
    [Theory]
    [InlineData(20, 34, 28, 40, 8, 20)]
    [InlineData(25, 32, 26, 38, 7, 20)]
    public void Demo_departures_get_the_levels_the_demo_script_writes(int seats, double predicted, int low, int high,
        int saver, int superSaver)
    {
        var plan = Plan(new DemandOutlook(predicted, low, high), seats, 45);
        Assert.Equal([0, saver, superSaver], plan.Select(p => p.ProtectionLevel));
    }
}
