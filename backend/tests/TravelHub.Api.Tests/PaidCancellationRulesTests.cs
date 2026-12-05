using TravelHub.Api.Common.Errors;
using TravelHub.Api.Features.Admin.Bookings;
using TravelHub.Api.Features.Bookings;

namespace TravelHub.Api.Tests;

public sealed class PaidCancellationRulesTests
{
    private static readonly DateOnly Today = new(2026, 12, 4);

    private static IReadOnlyDictionary<string, string[]> Errors(Action act) =>
        Assert.Throws<ApiValidationException>(act).Errors;

    [Fact]
    public void Staff_give_an_amount_and_a_reason()
    {
        Assert.Equal(new[] { "reason", "refundAmount" },
            Errors(() => PaidCancellationRules.Form(new PaidCancelRequest(null, "ok"))).Keys.Order());
        Assert.Contains("refundAmount", Errors(() => PaidCancellationRules.Form(new(-1m, "Khách đổi lịch"))).Keys);
        Assert.Equal(new ValidPaidCancel(0m, "Khách đổi lịch"),
            PaidCancellationRules.Form(new(0m, " Khách đổi lịch ")));
    }

    [Fact]
    public void Only_a_paid_order_whose_service_has_not_started_can_be_cancelled_here()
    {
        Assert.Null(PaidCancellationRules.Refusal(BookingItemStatus.Confirmed, Today.AddDays(1), Today));
        Assert.Contains("chưa thanh toán",
            PaidCancellationRules.Refusal(BookingItemStatus.AwaitingPayment, Today.AddDays(5), Today));
        Assert.Contains("Đã tới ngày", PaidCancellationRules.Refusal(BookingItemStatus.Confirmed, Today, Today));
        Assert.Contains("Đã tới ngày", PaidCancellationRules.Refusal(BookingItemStatus.Confirmed, null, Today));
    }

    [Fact]
    public void A_tour_refunds_at_least_the_fee_table_and_may_waive_the_fee_up_to_everything()
    {
        var quote = new CancellationQuoteDto(10, 30, 300_000m, 700_000m, false);
        var minimum = PaidCancellationRules.MinimumRefund(ServiceType.Tour, quote);
        Assert.Equal(700_000m, minimum);
        PaidCancellationRules.CheckAmount(700_000m, 1_000_000m, minimum);
        PaidCancellationRules.CheckAmount(1_000_000m, 1_000_000m, minimum);
        Assert.Contains("refundAmount",
            Errors(() => PaidCancellationRules.CheckAmount(699_999m, 1_000_000m, minimum)).Keys);
        Assert.Contains("refundAmount",
            Errors(() => PaidCancellationRules.CheckAmount(1_000_001m, 1_000_000m, minimum)).Keys);
    }

    [Fact]
    public void A_hotel_or_flight_refunds_anything_from_nothing_to_what_was_paid()
    {
        var minimum = PaidCancellationRules.MinimumRefund(ServiceType.Hotel, null);
        Assert.Equal(0m, minimum);
        PaidCancellationRules.CheckAmount(0m, 2_000_000m, minimum);
        PaidCancellationRules.CheckAmount(2_000_000m, 2_000_000m, minimum);
    }

    [Fact]
    public void System_refund_reasons_always_fit_the_column()
    {
        Assert.Equal("Công ty hủy chuyến: Bão", RefundReasons.DepartureCancelled("Bão"));
        var longest = RefundReasons.DepartureCancelled(new string('x', 500));
        Assert.Equal(RefundReasons.MaxLength, longest.Length);
        Assert.EndsWith("…", longest);
        Assert.True(PaidCancellationRules.RefundReason(new string('x', PaidCancellationRules.MaxReason)).Length
            <= RefundReasons.MaxLength);
    }
}
