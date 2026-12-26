using TravelHub.Api.Common.Errors;
using TravelHub.Api.Configuration;
using TravelHub.Api.Features.Admin.Bookings;

namespace TravelHub.Api.Tests;

/// <summary>
/// Moving a paid tour order to another departure of the same tour (plan-biz-6, 6c, decided options): only to a
/// departure costing the same or less for the same travellers; fee 0% from 15 days before, 10% from 7 to 14 days,
/// no change under 7 days; refund = what is still paid − the new price − the fee, never below zero.
/// </summary>
public sealed class DateChangeTests
{
    private static readonly DateOnly Today = new(2026, 12, 1);
    private static readonly IReadOnlyList<CancellationTier> Tiers = new BookingOptions().EffectiveDateChangeTiers;
    private static readonly DateChangeParty Party = new(2, 1, 0, 8_000_000m, 0m);

    [Theory]
    [InlineData(15, 0)]
    [InlineData(30, 0)]
    [InlineData(14, 10)]
    [InlineData(7, 10)]
    public void The_fee_follows_days_left_before_the_current_departure(int daysLeft, int percent)
    {
        Assert.Equal(percent, DateChangeRules.FeePercent(Today.AddDays(daysLeft), Today, Tiers));
    }

    [Fact]
    public void Under_seven_days_the_date_cannot_change()
    {
        Assert.Equal(409, Assert.Throws<ApiException>(() =>
            DateChangeRules.FeePercent(Today.AddDays(6), Today, Tiers)).StatusCode);
    }

    [Fact]
    public void The_new_price_counts_the_same_travellers_with_the_same_discount_share()
    {
        var fares = new DateChangeFares(3_000_000m, 2_000_000m, null);
        Assert.Equal(8_000_000m, DateChangeRules.NewPrice(Party, fares));
        // 10% discount on the order: the new price gets 10% off too.
        Assert.Equal(7_200_000m, DateChangeRules.NewPrice(Party with { Discount = 800_000m }, fares));
        // No child fare: children pay the adult fare, as when booking.
        Assert.Equal(9_000_000m, DateChangeRules.NewPrice(Party, fares with { Child = null }));
    }

    [Fact]
    public void A_more_expensive_departure_is_refused_with_the_reason()
    {
        var option = DateChangeRules.Evaluate(Party, new DateChangeFares(3_500_000m, 2_000_000m, null),
            paidLeft: 8_000_000m, feePercent: 0);
        Assert.False(option.Allowed);
        Assert.Equal(DateChangeRules.MoreExpensive, option.Refusal);
    }

    [Fact]
    public void The_refund_is_what_is_left_after_the_new_price_and_the_fee()
    {
        var cheaper = DateChangeRules.Evaluate(Party, new DateChangeFares(2_500_000m, 2_000_000m, null),
            paidLeft: 8_000_000m, feePercent: 10);
        Assert.True(cheaper.Allowed);
        Assert.Equal((7_000_000m, 800_000m, 200_000m), (cheaper.NewPrice, cheaper.Fee, cheaper.Refund));
        var same = DateChangeRules.Evaluate(Party, new DateChangeFares(3_000_000m, 2_000_000m, null),
            paidLeft: 8_000_000m, feePercent: 10);
        Assert.Equal(0m, same.Refund);
    }

    [Fact]
    public void Infants_need_a_departure_that_takes_infants()
    {
        var option = DateChangeRules.Evaluate(Party with { Infants = 1 }, new DateChangeFares(3_000_000m, null,
            null), paidLeft: 9_000_000m, feePercent: 0);
        Assert.False(option.Allowed);
        Assert.Contains("em bé", option.Refusal);
    }
}
