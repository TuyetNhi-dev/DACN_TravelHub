using TravelHub.Api.Features.RevenueManagement;

namespace TravelHub.Api.Tests;

public sealed class RevenueManagementTests
{
    private const int LargeCapacity = 500;

    /// <summary>Talluri &amp; van Ryzin (2004), The Theory and Practice of Revenue Management, Example 2.4 / §2.2.4:
    /// fares 1050, 950, 699, 520; demand N(17.3, 5.8), N(45.1, 15.0), N(39.6, 13.2), N(34.0, 11.3); EMSR-b protection
    /// levels y1 = 9.7, y2 = 53.3, y3 = 96.8.</summary>
    private static readonly FareClass[] TalluriExample =
    [
        new("1", 1050m, 17.3, 5.8), new("2", 950m, 45.1, 15.0),
        new("3", 699m, 39.6, 13.2), new("4", 520m, 34.0, 11.3),
    ];

    [Theory]
    [InlineData(0.5, 0)]
    [InlineData(0.975, 1.959964)]
    [InlineData(0.3, -0.524401)]
    [InlineData(0.001, -3.090232)]
    [InlineData(0.999, 3.090232)]
    public void Inverse_normal_matches_the_table(double p, double z) =>
        Assert.Equal(z, NormalDistribution.InverseCdf(p), 5);

    [Fact]
    public void Littlewood_hand_example_protects_35_seats()
    {
        // y* = 40 + 10·Φ⁻¹(0.3) = 40 − 5.244 = 34.76; rounded to the nearest seat (continuity correction) → 35.
        var high = new FareClass("cao", 1000m, 40, 10);
        Assert.Equal(34.756, Littlewood.Continuous(40, 10, 0.7, LargeCapacity), 3);
        Assert.Equal(35, Littlewood.ProtectionLevel(high, 700m, LargeCapacity));
    }

    [Theory]
    [InlineData(40, 10, 1000, 700, 100)]
    [InlineData(12.5, 4.2, 5_000_000, 3_500_000, 30)]
    [InlineData(80, 25, 900, 300, 60)]
    [InlineData(5, 0, 900, 800, 30)]
    public void Emsr_b_with_two_classes_is_littlewood(double mean, double sd, int highPrice, int lowPrice, int capacity)
    {
        var high = new FareClass("cao", highPrice, mean, sd);
        var plan = EmsrB.Optimize([high, new("thấp", lowPrice, 30, 8)], capacity);
        Assert.Equal([Littlewood.ProtectionLevel(high, lowPrice, capacity)], plan.ProtectionLevels);
    }

    [Fact]
    public void Emsr_b_three_class_textbook_example()
    {
        var levels = EmsrB.ContinuousLevels(TalluriExample[..3], LargeCapacity);
        Assert.Equal(9.7, levels[0], 1);
        Assert.Equal(53.3, levels[1], 1);
        Assert.Equal([10, 53], EmsrB.Optimize(TalluriExample[..3], LargeCapacity).ProtectionLevels);
    }

    [Fact]
    public void Emsr_b_four_class_textbook_example_and_booking_limits()
    {
        Assert.Equal(96.8, EmsrB.ContinuousLevels(TalluriExample, LargeCapacity)[2], 1);
        var plan = EmsrB.Optimize(TalluriExample, 120);
        Assert.Equal([10, 53, 97], plan.ProtectionLevels);
        Assert.Equal([120, 110, 67, 23], plan.BookingLimits);
    }

    [Fact]
    public void Known_demand_is_protected_exactly()
    {
        var plan = EmsrB.Optimize([new("cao", 1000m, 12, 0), new("thấp", 700m, 50, 0)], 40);
        Assert.Equal([12], plan.ProtectionLevels);
    }

    [Fact]
    public void No_demand_for_the_dearer_fares_protects_nothing()
    {
        var plan = EmsrB.Optimize([new("cao", 1000m, 0, 0), new("vừa", 850m, 0, 0), new("thấp", 700m, 20, 5)], 30);
        Assert.Equal([0, 0], plan.ProtectionLevels);
        Assert.Equal([30, 30, 30], plan.BookingLimits);
    }

    [Fact]
    public void A_single_class_may_sell_every_seat()
    {
        var plan = EmsrB.Optimize([new("duy nhất", 1000m, 25, 5)], 30);
        Assert.Empty(plan.ProtectionLevels);
        Assert.Equal([30], plan.BookingLimits);
        Assert.True(plan.Accepts(0, 1));
    }

    [Fact]
    public void Equal_fares_protect_nothing()
    {
        var plan = EmsrB.Optimize([new("a", 900m, 40, 10), new("b", 900m, 40, 10)], 50);
        Assert.Equal([0], plan.ProtectionLevels);
    }

    [Fact]
    public void Sold_out_departure_accepts_no_one()
    {
        var plan = EmsrB.Optimize(TalluriExample, 0);
        Assert.Equal([0, 0, 0], plan.ProtectionLevels);
        Assert.All(Enumerable.Range(0, 4), j => Assert.False(plan.Accepts(j, 0)));
    }

    [Fact]
    public void Protection_never_exceeds_the_seats_left_and_stays_nested()
    {
        // y1 = 80 + 10·Φ⁻¹(0.001) ≈ 49 > 30 seats left: every seat waits for the top fare.
        var plan = EmsrB.Optimize([new("a", 1000m, 80, 10), new("b", 999m, 1, 0), new("c", 300m, 80, 10)], 30);
        Assert.Equal([30, 30], plan.ProtectionLevels);
        Assert.Equal([30, 0, 0], plan.BookingLimits);
        Assert.False(plan.Accepts(1, 30));
        Assert.True(plan.Accepts(0, 30));
    }

    [Fact]
    public void Nesting_lets_a_class_sell_only_above_the_seats_kept_for_dearer_ones()
    {
        var plan = new ProtectionPlan(20, [5, 12]);
        Assert.True(plan.Accepts(2, 13));
        Assert.False(plan.Accepts(2, 12));
        Assert.True(plan.Accepts(1, 6));
        Assert.False(plan.Accepts(1, 5));
        Assert.True(plan.Accepts(0, 1));
    }

    [Fact]
    public void Unsorted_or_invalid_classes_are_rejected()
    {
        Assert.Throws<ArgumentException>(() => EmsrB.Optimize([new("a", 700m, 1, 1), new("b", 900m, 1, 1)], 10));
        Assert.Throws<ArgumentException>(() => EmsrB.Optimize([new("a", 900m, -1, 1)], 10));
        Assert.Throws<ArgumentException>(() => EmsrB.Optimize([], 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => EmsrB.Optimize(TalluriExample, -1));
    }

    [Fact]
    public void Default_classes_split_the_forecast_and_keep_its_spread()
    {
        var classes = new RevenueManagementOptions().Split(3_590_000m, 20, 4);
        Assert.Equal([3_590_000m, 3_051_500m, 2_513_000m], classes.Select(c => c.Price));
        Assert.Equal(20, classes.Sum(c => c.MeanDemand), 9);
        Assert.Equal(16, classes.Sum(c => c.DemandStdDev * c.DemandStdDev), 9);
        Assert.Equal(8, classes[1].MeanDemand, 9);
    }
}
