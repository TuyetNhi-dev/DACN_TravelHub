using TravelHub.Api.Features.Bookings;

namespace TravelHub.Api.Tests;

public sealed class BookingEmailTests
{
    private const string BaseUrl = "https://saihanh.example/";
    private static readonly BookingCustomerDto Customer = new("42", "Nguyễn <An>", "an@example.com", null);
    // 2026-12-01 03:10 UTC = 10:10 in Vietnam.
    private static readonly DateTime HoldUtc = new(2026, 12, 1, 3, 10, 0, DateTimeKind.Utc);

    private static BookingDetailDto Booking(string serviceType = ServiceType.Tour) => new(
        "7", "SH261201ABC", serviceType, "pending", "pending", "Đà Lạt 3N2Đ", null,
        new DateOnly(2026, 12, 20), null, 3_980_000m, 0m, 3_980_000m, null, null,
        HoldUtc.AddMinutes(-10), HoldUtc, new DateTime(2026, 12, 1, 3, 5, 0, DateTimeKind.Utc),
        [], [new PassengerDto("A", "adult", null, SecretNote), new PassengerDto("B", "adult", null)], null, false, true);

    // Special needs are sensitive: no email may carry them.
    private const string SecretNote = "Dị ứng hải sản nặng";

    [Fact]
    public void Hold_email_states_deadline_in_vietnam_time_amount_and_payment_link()
    {
        var mail = BookingEmail.BuildHoldCreated(Booking(), Customer, HoldUtc, BaseUrl);

        Assert.Equal("an@example.com", mail.ToAddress);
        Assert.Contains("10:10 01/12/2026", mail.Subject);
        Assert.Contains("3.980.000 ₫", mail.TextBody);
        Assert.Contains("Số khách: 2", mail.TextBody);
        Assert.Contains("https://saihanh.example/don-hang/7", mail.TextBody);
    }

    [Fact]
    public void No_booking_email_carries_a_passenger_note()
    {
        var booking = Booking();
        var mails = new[]
        {
            BookingEmail.BuildHoldCreated(booking, Customer, HoldUtc, BaseUrl),
            BookingEmail.BuildPaymentReceived(booking, Customer, BaseUrl),
            BookingEmail.BuildCancelled(booking, Customer, 100_000m, "Lý do", BaseUrl),
            BookingEmail.BuildRefundCompleted(booking, Customer, 100_000m, BaseUrl),
        };
        Assert.All(mails, mail => Assert.DoesNotContain(SecretNote, mail.TextBody + mail.HtmlBody + mail.Subject));
    }

    [Fact]
    public void Receipt_links_the_e_ticket_for_tours_only()
    {
        var tour = BookingEmail.BuildPaymentReceived(Booking(), Customer, BaseUrl);
        var hotel = BookingEmail.BuildPaymentReceived(Booking(ServiceType.Hotel), Customer, BaseUrl);

        Assert.Contains("/don-hang/7/ve", tour.TextBody);
        Assert.DoesNotContain("/ve", hotel.TextBody);
        Assert.Contains("10:05 01/12/2026", tour.TextBody);
    }

    [Fact]
    public void Customer_text_is_html_encoded()
    {
        var mail = BookingEmail.BuildPaymentReceived(Booking(), Customer, BaseUrl);

        Assert.DoesNotContain("<An>", mail.HtmlBody);
        Assert.Contains("Nguyễn <An>", mail.TextBody);
    }

    [Fact]
    public void Cancellation_email_says_what_comes_back()
    {
        var unpaid = BookingEmail.BuildCancelled(Booking(), Customer, null, null, BaseUrl);
        var noRefund = BookingEmail.BuildCancelled(Booking(), Customer, 0m, null, BaseUrl);
        var refunded = BookingEmail.BuildCancelled(Booking(), Customer, 2_786_000m, "Bão <số 9>", BaseUrl);

        Assert.Contains("SH261201ABC", unpaid.Subject);
        Assert.Contains("Số tiền hoàn: Đơn chưa thanh toán", unpaid.TextBody);
        Assert.Contains("Số tiền hoàn: Không hoàn tiền", noRefund.TextBody);
        Assert.DoesNotContain("Lý do", noRefund.TextBody);
        Assert.Contains("Số tiền hoàn: 2.786.000 ₫", refunded.TextBody);
        Assert.Contains("Lý do: Bão <số 9>", refunded.TextBody);
        Assert.DoesNotContain("<số 9>", refunded.HtmlBody);
        Assert.Contains("gửi email khi hoàn xong", refunded.TextBody);
        Assert.Contains("https://saihanh.example/don-hang/7", refunded.TextBody);
    }

    [Fact]
    public void Refund_email_states_the_amount_sent_back()
    {
        var mail = BookingEmail.BuildRefundCompleted(Booking(), Customer, 2_786_000m, BaseUrl);

        Assert.Contains("Đã hoàn tiền đơn SH261201ABC", mail.Subject);
        Assert.Contains("Số tiền đã hoàn: 2.786.000 ₫", mail.TextBody);
    }
}
