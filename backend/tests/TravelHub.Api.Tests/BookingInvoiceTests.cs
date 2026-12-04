using TravelHub.Api.Common.Errors;
using TravelHub.Api.Features.Admin.Bookings;
using TravelHub.Api.Features.Bookings;

namespace TravelHub.Api.Tests;

public sealed class BookingInvoiceTests
{
    private static BookingInvoiceInput Input(string? taxCode = "0312345678") =>
        new(" Công ty TNHH Du lịch A ", taxCode, "12 Lê Lợi, Quận 1, TP.HCM", " KeToan@CongTyA.vn ");

    private static IReadOnlyDictionary<string, string[]> Errors(BookingInvoiceInput input) =>
        Assert.Throws<ApiValidationException>(() => BookingInvoiceRules.Validate(input)).Errors;

    [Fact]
    public void All_empty_means_no_invoice_and_a_full_request_is_trimmed()
    {
        Assert.Null(BookingInvoiceRules.Validate(null));
        Assert.Null(BookingInvoiceRules.Validate(new BookingInvoiceInput(" ", null, "", null)));
        var invoice = BookingInvoiceRules.Validate(Input())!;
        Assert.Equal("Công ty TNHH Du lịch A", invoice.CompanyName);
        Assert.Equal("ketoan@congtya.vn", invoice.Email);
    }

    [Theory]
    [InlineData("0312345678")]
    [InlineData("0312345678-001")]
    public void Tax_codes_of_10_digits_or_a_dependent_unit_are_accepted(string taxCode) =>
        Assert.Equal(taxCode, BookingInvoiceRules.Validate(Input(taxCode))!.TaxCode);

    [Theory]
    [InlineData("031234567")]
    [InlineData("03123456789")]
    [InlineData("0312345678-01")]
    [InlineData("MST0312345")]
    public void Other_tax_codes_are_refused(string taxCode) =>
        Assert.Contains("invoice.taxCode", Errors(Input(taxCode)).Keys);

    [Fact]
    public void A_half_filled_request_names_every_missing_field()
    {
        var errors = Errors(new BookingInvoiceInput("Công ty A", null, null, "not-an-email"));
        Assert.Equal(new[] { "invoice.address", "invoice.email", "invoice.taxCode" }, errors.Keys.Order());
    }

    [Fact]
    public void An_invoice_number_is_required_and_short()
    {
        Assert.Equal("HD0001", BookingInvoiceRules.InvoiceNumber(new IssueInvoiceRequest(" HD0001 ")));
        Assert.Throws<ApiValidationException>(() => BookingInvoiceRules.InvoiceNumber(new IssueInvoiceRequest(" ")));
        Assert.Throws<ApiValidationException>(
            () => BookingInvoiceRules.InvoiceNumber(new IssueInvoiceRequest(new string('9', 51))));
    }

    private static BookingDetailRow Row(string itemStatus, BookingInvoiceDto? invoice) => new(
        new BookingSummaryDto("7", "SH1", ServiceType.Tour, "confirmed", itemStatus, "Tour", null, null, 1m,
            DateTime.UtcNow, null, null), 1m, 0m, 1, null, null, null, null, [], null, invoice);

    [Fact]
    public void Staff_record_an_invoice_only_for_a_paid_order_that_asked_for_one_and_has_none()
    {
        var asked = new BookingInvoiceDto("Công ty A", "0312345678", "HCM", "a@b.vn");
        Assert.Null(InvoiceService.Refusal(Row(BookingItemStatus.Confirmed, asked)));
        Assert.Null(InvoiceService.Refusal(Row(BookingItemStatus.Completed, asked)));
        Assert.Contains("chưa yêu cầu", InvoiceService.Refusal(Row(BookingItemStatus.Confirmed, null)));
        Assert.Contains("đã thanh toán", InvoiceService.Refusal(Row(BookingItemStatus.Pending, asked)));
        Assert.Contains("đã được ghi", InvoiceService.Refusal(Row(BookingItemStatus.Confirmed,
            asked with { InvoiceNumber = "HD1", IssuedAt = DateTime.UtcNow })));
    }
}
