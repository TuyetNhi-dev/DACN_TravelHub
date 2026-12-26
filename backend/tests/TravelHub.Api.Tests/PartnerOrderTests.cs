using TravelHub.Api.Common.Errors;
using TravelHub.Api.Configuration;
using TravelHub.Api.Features.Admin.Bookings;
using TravelHub.Api.Features.Bookings;

namespace TravelHub.Api.Tests;

/// <summary>
/// Hotel and ordinary flight orders go through the partner: once staff confirm, the customer has a payment window
/// (Booking:PartnerPaymentHours, default 24); past it the order is cancelled once. Staff cancelling or rejecting
/// must say why, and the customer is told.
/// </summary>
public sealed class PartnerOrderTests
{
    private static readonly DateTime Now = new(2026, 12, 1, 3, 0, 0, DateTimeKind.Utc);
    private const string BaseUrl = "https://saihanh.example/";
    private static readonly BookingCustomerDto Customer = new("42", "Nguyễn An", "an@example.com", null);

    [Fact]
    public void Partner_payment_window_defaults_to_24_hours()
    {
        Assert.Equal(TimeSpan.FromHours(24), new BookingOptions().PartnerPaymentWindow);
        Assert.Equal(TimeSpan.FromHours(6), new BookingOptions { PartnerPaymentHours = 6 }.PartnerPaymentWindow);
        Assert.Equal(TimeSpan.FromHours(24), new BookingOptions { PartnerPaymentHours = 0 }.PartnerPaymentWindow);
    }

    [Fact]
    public void A_confirmed_partner_order_is_payable_until_its_deadline()
    {
        Assert.True(BookingLifecycle.CanPay(false, BookingItemStatus.AwaitingPayment, null, Now, Now.AddMinutes(1)));
        Assert.False(BookingLifecycle.CanPay(false, BookingItemStatus.AwaitingPayment, null, Now, Now));
        Assert.True(BookingLifecycle.IsPaymentOverdue(false, BookingItemStatus.AwaitingPayment, Now, Now));
        Assert.False(BookingLifecycle.IsPaymentOverdue(false, BookingItemStatus.AwaitingPayment, Now.AddSeconds(1),
            Now));
        // Seat holds keep their own deadline; an order with no partner deadline (older ones) stays payable.
        Assert.False(BookingLifecycle.IsPaymentOverdue(true, BookingItemStatus.Pending, Now, Now));
        Assert.False(BookingLifecycle.IsPaymentOverdue(false, BookingItemStatus.AwaitingPayment, null, Now));
        Assert.False(BookingLifecycle.IsPaymentOverdue(false, BookingItemStatus.Confirmed, Now.AddDays(-1), Now));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData("abcd")]
    public void Cancelling_or_rejecting_needs_a_reason(string? reason)
    {
        var error = Assert.Throws<ApiValidationException>(() => StaffReasonRules.Valid(reason));
        Assert.Contains("reason", error.Errors.Keys);
        Assert.Throws<ApiValidationException>(() => StaffReasonRules.Valid(new string('x', 501)));
    }

    [Fact]
    public void A_reason_is_kept_trimmed()
    {
        Assert.Equal("Đối tác hết phòng", StaffReasonRules.Valid("  Đối tác hết phòng "));
    }

    private static BookingDetailDto Hotel() => new(
        "7", "SH261201HTL", ServiceType.Hotel, "pending", "awaiting_payment", "Khách sạn Biển Xanh", null,
        new DateOnly(2026, 12, 20), new DateOnly(2026, 12, 22), 2_000_000m, 0m, 2_000_000m, "HTL-889", null,
        Now.AddHours(-2), null, null, [], [], null, false, true);

    [Fact]
    public void Confirmation_email_invites_payment_before_the_deadline_in_vietnam_time()
    {
        var mail = BookingEmail.BuildPartnerConfirmed(Hotel(), Customer, Now.AddHours(24), BaseUrl);

        // 2026-12-02 03:00 UTC = 10:00 in Vietnam.
        Assert.Contains("Đối tác đã xác nhận", mail.Subject);
        Assert.Contains("mời thanh toán trước 10:00 02/12/2026", mail.Subject);
        Assert.Contains("https://saihanh.example/don-hang/7", mail.TextBody);
    }

    [Fact]
    public void Rejection_email_names_the_partner_refusal_and_the_reason()
    {
        var mail = BookingEmail.BuildPartnerRejected(Hotel(), Customer, "Khách sạn hết phòng ngày 20/12", BaseUrl);

        Assert.Contains("Đối tác từ chối", mail.Subject);
        Assert.Contains("Khách sạn hết phòng ngày 20/12", mail.TextBody);
        Assert.Contains("chưa thanh toán", mail.TextBody);
    }
}
