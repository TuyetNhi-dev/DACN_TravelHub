using System.Text.RegularExpressions;
using MySqlConnector;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Data;

namespace TravelHub.Api.Features.Bookings;

/// <summary>Company details for a VAT invoice; all fields empty means "no invoice".</summary>
public sealed record BookingInvoiceInput(string? CompanyName, string? TaxCode, string? Address, string? Email);

/// <summary>
/// The invoice asked for on an order (migration 022). InvoiceNumber and IssuedAt are set by staff once it is issued
/// on the external e-invoice software; from then on the customer can no longer change the details.
/// </summary>
public sealed record BookingInvoiceDto(string CompanyName, string TaxCode, string Address, string Email,
    string? InvoiceNumber = null, DateTime? IssuedAt = null);

public sealed record IssueInvoiceRequest(string? InvoiceNumber);

/// <summary>Server rules of the invoice details. Pure, so every rule is unit-tested.</summary>
public static partial class BookingInvoiceRules
{
    public const int MaxInvoiceNumber = 50;

    /// <summary>Null when every field is empty (no invoice asked); otherwise all four must be valid.</summary>
    public static BookingInvoiceDto? Validate(BookingInvoiceInput? input)
    {
        var name = Trim(input?.CompanyName);
        var taxCode = Trim(input?.TaxCode);
        var address = Trim(input?.Address);
        var email = Trim(input?.Email)?.ToLowerInvariant();
        if (name is null && taxCode is null && address is null && email is null) return null;
        var errors = new ValidationErrors();
        errors.AddIf(name is null || name.Length > 255, "invoice.companyName", "Nhập tên đơn vị (tối đa 255 ký tự).");
        errors.AddIf(taxCode is null || !TaxCodePattern().IsMatch(taxCode), "invoice.taxCode",
            "Mã số thuế gồm 10 chữ số, hoặc 10 chữ số kèm -XXX cho đơn vị phụ thuộc.");
        errors.AddIf(address is null || address.Length > 400, "invoice.address", "Nhập địa chỉ (tối đa 400 ký tự).");
        errors.AddIf(email is null || email.Length > 254 || !EmailPattern().IsMatch(email), "invoice.email",
            "Email nhận hóa đơn không hợp lệ.");
        errors.ThrowIfAny();
        return new BookingInvoiceDto(name!, taxCode!, address!, email!);
    }

    public static string InvoiceNumber(IssueInvoiceRequest request) =>
        Trim(request.InvoiceNumber) is { Length: <= MaxInvoiceNumber } number
            ? number
            : throw new ApiValidationException(new Dictionary<string, string[]>
            {
                ["invoiceNumber"] = [$"Nhập số hóa đơn (tối đa {MaxInvoiceNumber} ký tự)."],
            });

    /// <summary>Reads the invoice columns of a bookings row (SummarySelect).</summary>
    public static BookingInvoiceDto? Read(MySqlDataReader r) =>
        r.GetNullableString("invoice_company_name") is { } name
            ? new BookingInvoiceDto(name, r.GetString("invoice_tax_code"), r.GetString("invoice_address"),
                r.GetString("invoice_email"), r.GetNullableString("invoice_number"),
                r.GetNullableUtcDateTime("invoice_issued_at"))
            : null;

    private static string? Trim(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    [GeneratedRegex(@"^\d{10}(-\d{3})?$")]
    private static partial Regex TaxCodePattern();

    [GeneratedRegex(@"^[^\s@]+@[^\s@]+\.[^\s@]+$")]
    private static partial Regex EmailPattern();
}
