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
        [], [new PassengerDto("A", "adult", null), new PassengerDto("B", "adult", null)], null, false, true);

    [Fact]
    public void Hold_email_states_deadline_in_vietnam_time_amount_and_payment_link()
    {
        var mail = BookingEmail.BuildHoldCreated(Booking(), Customer, HoldUtc, BaseUrl);

        Assert.Equal("an@example.com", mail.ToAddress);
        Assert.Contains("10:10 01/12/2026", mail.Subject);
        Assert.Contains("3.980.000 ₫", mail.TextBody);
        Assert.Contains("Số khách: 2", mail.TextBody);
        Assert.Contains("https://saihanh.example/bookings/7", mail.TextBody);
    }

    [Fact]
    public void Receipt_links_the_e_ticket_for_tours_only()
    {
        var tour = BookingEmail.BuildPaymentReceived(Booking(), Customer, BaseUrl);
        var hotel = BookingEmail.BuildPaymentReceived(Booking(ServiceType.Hotel), Customer, BaseUrl);

        Assert.Contains("/bookings/7/ve", tour.TextBody);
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
}
