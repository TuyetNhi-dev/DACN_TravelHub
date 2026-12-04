using TravelHub.Api.Common.Errors;
using TravelHub.Api.Features.Admin.FlightDeals;

namespace TravelHub.Api.Tests;

public sealed class FlightDealRulesTests
{
    private static readonly DateTime Now = new(2026, 12, 4, 3, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Tomorrow = Now.AddDays(1);

    private static FlightOfferState Deal(int? allotment, int sold, DateTime? departAt = null) =>
        new(allotment, sold, departAt ?? Tomorrow);

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    [InlineData(501)]
    public void An_allotment_outside_1_to_500_is_a_form_error(int seats) =>
        Assert.Contains("allotmentSeats",
            Assert.Throws<ApiValidationException>(() => FlightDealRules.Allotment(new(seats))).Errors.Keys);

    [Fact]
    public void Empty_means_remove_the_deal() => Assert.Null(FlightDealRules.Allotment(new(null)));

    [Fact]
    public void An_allotment_may_grow_or_shrink_down_to_the_seats_sold_or_held()
    {
        Assert.Null(FlightDealRules.RefuseAllotment(Deal(10, 4), 4, Now));
        Assert.Null(FlightDealRules.RefuseAllotment(Deal(10, 4), 30, Now));
        Assert.Null(FlightDealRules.RefuseAllotment(Deal(null, 0), 15, Now));
        Assert.Contains("4 ghế", FlightDealRules.RefuseAllotment(Deal(10, 4), 3, Now));
    }

    [Fact]
    public void A_deal_is_removed_only_while_no_seat_is_sold_or_held()
    {
        Assert.Null(FlightDealRules.RefuseAllotment(Deal(10, 0), null, Now));
        Assert.Contains("không gỡ được", FlightDealRules.RefuseAllotment(Deal(10, 2), null, Now));
    }

    [Fact]
    public void Nothing_changes_once_the_flight_has_left()
    {
        var left = Deal(10, 0, Now);
        Assert.Contains("đã khởi hành", FlightDealRules.RefuseAllotment(left, 12, Now));
        Assert.Contains("đã khởi hành", FlightDealRules.RefuseChange(left, Now));
        Assert.Null(FlightDealRules.RefuseChange(Deal(10, 0), Now));
    }

    [Fact]
    public void Only_active_and_disabled_can_be_set_and_featured_needs_a_choice()
    {
        Assert.Equal("disabled", FlightDealRules.Status(new("disabled")));
        Assert.Throws<ApiValidationException>(() => FlightDealRules.Status(new("expired")));
        Assert.Throws<ApiValidationException>(() => FlightDealRules.Featured(new(null)));
        Assert.True(FlightDealRules.Featured(new(true)));
    }
}
