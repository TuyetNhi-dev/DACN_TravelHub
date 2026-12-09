using System.Text.Json;
using TravelHub.Api.Configuration;
using TravelHub.Api.Features.Bookings;
using TravelHub.Api.Features.Tours;

namespace TravelHub.Api.Tests;

/// <summary>What the tour page and the payment countdown read: hold minutes, server clock, tour to rebook.</summary>
public sealed class HoldCountdownTests
{
    private static readonly DateTime Now = new(2026, 12, 7, 8, 0, 0, DateTimeKind.Utc);

    private static BookingDetailRow Row(string? tourId) => new(
        new BookingSummaryDto("7", "SH1", ServiceType.Tour, "pending", "pending", "Tour", null, null, 1m,
            Now, Now.AddMinutes(10), null), 1m, 0m, 1, null, null, null, null, [], TourId: tourId);

    [Theory]
    [InlineData(15, 15)]
    [InlineData(0, BookingOptions.DefaultTourHoldMinutes)]
    [InlineData(-5, BookingOptions.DefaultTourHoldMinutes)]
    public void Tour_page_hold_minutes_follow_the_booking_setting(int configured, int shown) =>
        Assert.Equal(shown, new BookingOptions { TourHoldMinutes = configured }.HoldMinutesFor(ServiceType.Tour));

    [Fact]
    public void Order_page_hold_minutes_follow_the_setting_of_the_order_type()
    {
        var options = new BookingOptions { TourHoldMinutes = 12, DealHoldMinutes = 0 };
        Assert.Equal(12, options.HoldMinutesFor(ServiceType.Tour));
        Assert.Equal(BookingOptions.DefaultDealHoldMinutes, options.HoldMinutesFor(ServiceType.Flight));
    }

    [Fact]
    public void Customer_detail_carries_the_server_clock_and_the_tour_to_rebook()
    {
        var detail = BookingMapper.ToDetail(Row("92"), false, true, includeCustomer: false, serverNow: Now);

        Assert.Equal(("92", Now), (detail.TourId, detail.ServerNow));
        var json = JsonSerializer.SerializeToElement(detail, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.Equal("92", json.GetProperty("tourId").GetString());
        Assert.Equal(Now, json.GetProperty("serverNow").GetDateTime());
    }

    [Fact]
    public void Staff_and_email_reads_have_no_server_clock_and_hotels_have_no_tour()
    {
        var detail = BookingMapper.ToDetail(Row(null), false, false, includeCustomer: true);
        Assert.Null(detail.ServerNow);
        Assert.Null(detail.TourId);
    }
}
