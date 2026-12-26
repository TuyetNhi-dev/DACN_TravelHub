using TravelHub.Api.Common.Errors;
using TravelHub.Api.Features.Admin.Bookings;
using TravelHub.Api.Features.Bookings;

namespace TravelHub.Api.Tests;

/// <summary>
/// Staff remove some travellers from a paid tour order: the cancelled part is priced from the order's own lines
/// (less its share of the discount), the fee table applies to that part, and the order keeps at least one adult.
/// </summary>
public sealed class PartialCancelTests
{
    private static readonly IReadOnlyList<PriceLineDto> Lines =
    [
        new(BookingPricing.AdultLabel, 2, 3_000_000m, 6_000_000m),
        new(BookingPricing.ChildLabel, 1, 2_000_000m, 2_000_000m),
        new(BookingPricing.InfantLabel, 1, 500_000m, 500_000m),
    ];

    private static readonly IReadOnlyList<PartialCancelPassenger> Party =
    [
        new(1, PassengerType.Adult, false), new(2, PassengerType.Adult, false),
        new(3, PassengerType.Child, false), new(4, PassengerType.Infant, false),
    ];

    private static PartialCancelPlan Plan(ulong[] ids, decimal discount = 0,
        IReadOnlyList<PartialCancelPassenger>? party = null) =>
        PartialCancelRules.Plan(party ?? Party, ids, Lines, 8_500_000m, discount);

    [Fact]
    public void The_cancelled_part_is_priced_from_the_order_lines()
    {
        var plan = Plan([3]);
        Assert.Equal((0, 1, 0, 1), (plan.Adults, plan.Children, plan.Infants, plan.Seats));
        Assert.Equal(2_000_000m, plan.CancelledAmount);
        Assert.Equal([2, 1], plan.RemainingLines.Select(l => l.Quantity));
        Assert.DoesNotContain(plan.RemainingLines, l => l.Label == BookingPricing.ChildLabel);
    }

    [Fact]
    public void The_order_discount_is_shared_out_in_proportion()
    {
        // 850,000 off 8,500,000: a 2,000,000 share carries 200,000 of it.
        Assert.Equal(1_800_000m, Plan([3], discount: 850_000m).CancelledAmount);
    }

    [Fact]
    public void Infants_take_no_seat()
    {
        var plan = Plan([4]);
        Assert.Equal((0, 0, 1, 0), (plan.Adults, plan.Children, plan.Infants, plan.Seats));
    }

    [Fact]
    public void At_least_one_adult_stays_and_infants_never_outnumber_adults()
    {
        Assert.Equal(409, Assert.Throws<ApiException>(() => Plan([1, 2])).StatusCode);
        Assert.Throws<ApiValidationException>(() => Plan([2], party:
            [new(1, PassengerType.Adult, false), new(2, PassengerType.Adult, false),
             new(4, PassengerType.Infant, false), new(5, PassengerType.Infant, false)]));
    }

    [Fact]
    public void The_whole_order_is_cancelled_with_the_paid_cancellation_instead()
    {
        var error = Assert.Throws<ApiException>(() => Plan([1, 2, 3, 4]));
        Assert.Equal(409, error.StatusCode);
        Assert.Contains("Hủy đơn đã thanh toán", error.Message);
    }

    [Fact]
    public void A_checked_in_traveller_cannot_be_removed()
    {
        var party = Party.Select(p => p.Id == 3 ? p with { CheckedIn = true } : p).ToList();
        Assert.Equal(409, Assert.Throws<ApiException>(() => Plan([3], party: party)).StatusCode);
    }

    [Fact]
    public void Unknown_or_missing_travellers_are_refused()
    {
        Assert.Throws<ApiValidationException>(() => Plan([]));
        Assert.Throws<ApiValidationException>(() => Plan([99]));
    }

    [Fact]
    public void The_customer_email_names_who_was_removed_the_refund_and_the_new_ticket()
    {
        var booking = new BookingDetailDto("7", "SH1", ServiceType.Tour, "confirmed", "confirmed", "Hạ Long", null,
            new DateOnly(2027, 1, 10), null, 8_500_000m, 0m, 8_500_000m, null, null,
            new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc), null, null, [], [], null, false, false);
        var mail = BookingEmail.BuildPassengersCancelled(booking, new BookingCustomerDto("1", "An", "an@example.com",
            null), ["Bé Thử"], 1_800_000m, "https://saihanh.example/");

        Assert.Contains("đã hủy 1 khách", mail.Subject);
        Assert.Contains("Bé Thử", mail.TextBody);
        Assert.Contains("1.800.000 ₫", mail.TextBody);
        Assert.Contains("https://saihanh.example/don-hang/7/ve", mail.TextBody);
    }
}
