using TravelHub.Api.Common.Errors;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Admin.Hotels;

namespace TravelHub.Api.Tests;

public sealed class AdminHotelRulesTests
{
    private static readonly DateOnly Jan1 = new(2027, 1, 1);
    private static readonly DateOnly Jan10 = new(2027, 1, 10);
    private static readonly DateOnly Jan11 = new(2027, 1, 11);
    private static readonly DateOnly Jan20 = new(2027, 1, 20);

    private static SaveHotelOfferRequest Offer(decimal? price = 1_000_000m, DateOnly? from = null,
        DateOnly? to = null, string? status = null) =>
        new(from ?? Jan1, to ?? Jan10, price, null, null, status);

    private static IReadOnlyDictionary<string, string[]> Errors(Action act) =>
        Assert.Throws<ApiValidationException>(act).Errors;

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void A_price_must_be_above_zero(int price) =>
        Assert.Contains("nightlyPrice", Errors(() => AdminHotelValidator.Offer(Offer(price))).Keys);

    [Fact]
    public void A_missing_price_or_dates_are_refused()
    {
        var errors = Errors(() => AdminHotelValidator.Offer(new(null, null, null, null, null, null)));
        Assert.Equal(new[] { "nightlyPrice", "validFrom", "validTo" }, errors.Keys.Order());
    }

    [Fact]
    public void The_end_date_cannot_come_before_the_start() =>
        Assert.Contains("validTo", Errors(() => AdminHotelValidator.Offer(Offer(from: Jan10, to: Jan1))).Keys);

    [Fact]
    public void A_one_night_range_and_the_defaults_are_accepted()
    {
        var offer = AdminHotelValidator.Offer(Offer(from: Jan1, to: Jan1));
        Assert.Equal((HotelOfferStatus.Active, false), (offer.Status, offer.IsNonRefundable));
    }

    [Fact]
    public void Only_active_and_disabled_can_be_set() =>
        Assert.Contains("status", Errors(() => AdminHotelValidator.Offer(Offer(status: "expired"))).Keys);

    [Fact]
    public void Ranges_sharing_a_day_overlap_and_back_to_back_ranges_do_not()
    {
        OfferRange[] stored = [new(1, Jan1, Jan10)];
        Assert.Null(AdminHotelValidator.FindOverlap(stored, Jan11, Jan20, null));
        Assert.Equal(1UL, AdminHotelValidator.FindOverlap(stored, Jan10, Jan20, null)?.Id);
        Assert.Equal(1UL, AdminHotelValidator.FindOverlap(stored, new(2026, 12, 1), new(2027, 2, 1), null)?.Id);
    }

    [Fact]
    public void An_edited_range_is_not_compared_with_itself()
    {
        OfferRange[] stored = [new(1, Jan1, Jan10), new(2, Jan11, Jan20)];
        Assert.Null(AdminHotelValidator.FindOverlap(stored, Jan1, new(2027, 1, 5), 1));
        Assert.Equal(2UL, AdminHotelValidator.FindOverlap(stored, Jan1, Jan11, 1)?.Id);
    }

    [Fact]
    public void Hotel_and_room_forms_check_their_fields()
    {
        var hotel = Errors(() => AdminHotelValidator.Hotel(new("A", null, null, null, 6, "deleted")));
        Assert.Equal(new[] { "locationId", "name", "starRating", "status" }, hotel.Keys.Order());
        var room = Errors(() => AdminHotelValidator.RoomType(new("Phòng", 0, null)));
        Assert.Equal(new[] { "maxGuests" }, room.Keys);
        Assert.Equal(AdminHotelStatus.Active,
            AdminHotelValidator.Hotel(new(" Khách sạn A ", "3", null, null, null, null)).Status);
    }

    [Fact]
    public void Only_a_nationwide_scope_reaches_hotels()
    {
        var branch = new ScopeSet(false, new HashSet<ulong> { 3 });
        var branchManager = new AdminAccess(7, false, branch, branch);
        var nationwideStaff = new AdminAccess(7, false, ScopeSet.Everything, ScopeSet.None);
        var nationwideManager = new AdminAccess(7, false, ScopeSet.Everything, ScopeSet.Everything);
        Assert.Equal((false, false), (branchManager.CanViewNationwide, branchManager.CanManageNationwide));
        Assert.Equal((true, false), (nationwideStaff.CanViewNationwide, nationwideStaff.CanManageNationwide));
        Assert.Equal((true, true), (nationwideManager.CanViewNationwide, nationwideManager.CanManageNationwide));
    }
}
