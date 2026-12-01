using TravelHub.Api.Common.Errors;
using TravelHub.Api.Features.Bookings;

namespace TravelHub.Api.Tests;

/// <summary>Đặt hộ (migration 020): a separate contact on the order, and who gets the booking emails.</summary>
public sealed class BookingContactTests
{
    private static readonly BookingCustomerDto Owner = new("42", "Nguyễn Văn An", "an@example.com", "0912345678");

    [Fact]
    public void No_contact_means_the_account_holder()
    {
        Assert.Null(BookingRequestValidator.Contact(null));
    }

    [Fact]
    public void Contact_is_normalised_and_email_is_optional()
    {
        var contact = BookingRequestValidator.Contact(
            new BookingContactInput("  Trần Thị Bình ", "+84 903.123.456", " "));

        Assert.Equal(new BookingContactDto("Trần Thị Bình", "0903123456", null), contact);
        Assert.Equal("binh@example.com",
            BookingRequestValidator.Contact(new BookingContactInput("Bình", "0903123456", "Binh@Example.com "))!.Email);
    }

    [Fact]
    public void Contact_needs_a_name_and_a_vietnamese_phone()
    {
        var error = Assert.Throws<ApiValidationException>(() =>
            BookingRequestValidator.Contact(new BookingContactInput("B", "12345", "not-an-email")));

        Assert.Equal(["contact.email", "contact.fullName", "contact.phone"], error.Errors.Keys.Order());
    }

    [Fact]
    public void Emails_go_to_the_owner_and_to_a_different_contact_once()
    {
        Assert.Equal([Owner], BookingEmail.Recipients(Owner, null));
        Assert.Equal([Owner], BookingEmail.Recipients(Owner, new BookingContactDto("Bình", "0903123456", null)));
        Assert.Equal([Owner],
            BookingEmail.Recipients(Owner, new BookingContactDto("Bình", "0903123456", "AN@example.com")));

        var both = BookingEmail.Recipients(Owner, new BookingContactDto("Bình", "0903123456", "binh@example.com"));
        Assert.Equal(["an@example.com", "binh@example.com"], both.Select(r => r.Email));
        Assert.Equal("Bình", both[1].FullName);
    }

    [Fact]
    public void The_contact_email_has_no_links_to_the_owner_only_order_page()
    {
        var booking = new BookingDetailDto("7", "SH1", ServiceType.Tour, "confirmed", "confirmed", "Đà Lạt", null,
            new DateOnly(2026, 12, 20), null, 1m, 0m, 1m, null, null, DateTime.UtcNow, null, DateTime.UtcNow, [], [],
            Owner, false, false);
        var contact =
            BookingEmail.Recipients(Owner, new BookingContactDto("Bình", "0903123456", "binh@example.com"))[1];

        Assert.Contains("/don-hang/7", BookingEmail.BuildPaymentReceived(booking, Owner, "https://x").TextBody);
        Assert.DoesNotContain("/don-hang/7", BookingEmail.BuildPaymentReceived(booking, contact, "https://x").TextBody);
    }
}
