using TravelHub.Api.Configuration;
using TravelHub.Api.Features.Bookings;

namespace TravelHub.Api.Tests;

/// <summary>Fee table "Mẫu A" (ROADMAP 7.2) and who may cancel a paid order.</summary>
public sealed class CancellationPolicyTests
{
    private static readonly DateOnly Departure = new(2026, 12, 20);
    private static readonly IReadOnlyList<CancellationTier> Tiers = new BookingOptions().EffectiveCancellationTiers;

    private static CancellationQuoteDto Quote(int daysBefore, bool nonRefundable = false) =>
        CancellationPolicy.Quote(10_000_000m, Departure, Departure.AddDays(-daysBefore), nonRefundable, Tiers);

    [Theory]
    [InlineData(30, 10)]
    [InlineData(15, 10)]
    [InlineData(14, 30)]
    [InlineData(8, 30)]
    [InlineData(7, 50)]
    [InlineData(4, 50)]
    [InlineData(3, 75)]
    [InlineData(1, 75)]
    [InlineData(0, 100)]
    public void Fee_follows_the_days_left_before_departure(int daysBefore, int expectedPercent)
    {
        var quote = Quote(daysBefore);

        Assert.Equal(daysBefore, quote.DaysBeforeDeparture);
        Assert.Equal(expectedPercent, quote.FeePercent);
        Assert.Equal(10_000_000m, quote.Fee + quote.RefundAmount);
    }

    [Fact]
    public void Promotional_departures_refund_nothing_even_far_ahead()
    {
        var quote = Quote(60, nonRefundable: true);

        Assert.Equal(100, quote.FeePercent);
        Assert.Equal(0m, quote.RefundAmount);
    }

    [Fact]
    public void Fee_is_rounded_to_whole_dong()
    {
        var quote = CancellationPolicy.Quote(1_999_999m, Departure, Departure.AddDays(-10), false, Tiers);

        Assert.Equal(600_000m, quote.Fee); // 30% of 1 999 999 = 599 999.7
        Assert.Equal(1_399_999m, quote.RefundAmount);
    }

    [Fact]
    public void Configured_tiers_replace_the_defaults_and_are_read_furthest_first()
    {
        var options = new BookingOptions
        {
            CancellationTiers =
                [new() { MinDaysBefore = 7, FeePercent = 50 }, new() { MinDaysBefore = 30, FeePercent = 0 }],
        };
        var quote = CancellationPolicy.Quote(1_000_000m, Departure, Departure.AddDays(-40), false,
            options.EffectiveCancellationTiers);

        Assert.Equal(0, quote.FeePercent);
        Assert.Equal(100, CancellationPolicy.Quote(1_000_000m, Departure, Departure.AddDays(-2), false,
            options.EffectiveCancellationTiers).FeePercent);
    }

    [Theory]
    [InlineData(ServiceType.Tour, BookingItemStatus.Confirmed, 1, true)]
    [InlineData(ServiceType.Tour, BookingItemStatus.Confirmed, 0, false)] // departure day: hotline only
    [InlineData(ServiceType.Tour, BookingItemStatus.Completed, 5, false)]
    [InlineData(ServiceType.Hotel, BookingItemStatus.Confirmed, 5, false)] // partner bookings stay with staff
    [InlineData(ServiceType.Flight, BookingItemStatus.Confirmed, 5, false)]
    public void Only_paid_tours_before_departure_day_are_cancelled_by_the_customer(string type, string status,
        int daysBefore, bool expected)
    {
        Assert.Equal(expected,
            BookingLifecycle.CustomerCanCancelPaid(type, status, Departure, Departure.AddDays(-daysBefore)));
    }
}
