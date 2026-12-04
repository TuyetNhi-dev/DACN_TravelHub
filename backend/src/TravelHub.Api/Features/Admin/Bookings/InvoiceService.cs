using TravelHub.Api.Common.Errors;
using TravelHub.Api.Common.Http;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Admin.Audit;
using TravelHub.Api.Features.Auth;
using TravelHub.Api.Features.Bookings;

namespace TravelHub.Api.Features.Admin.Bookings;

/// <summary>
/// Records the company VAT invoice issued for an order on the external e-invoice software. Every operator who
/// handles the order may do it (like confirming it). Checks: role (403), form (400), the order in scope (404), then
/// that it asked for an invoice, is paid and has none yet (409).
/// </summary>
public sealed class InvoiceService(AdminAccessService accessService, BookingRepository repository,
    AdminBookingService bookings)
{
    private const string NotFound = "Không tìm thấy đơn đặt chỗ.";

    public async Task<BookingDetailDto> MarkIssuedAsync(Account account, string rawId, IssueInvoiceRequest request,
        CancellationToken ct)
    {
        var access = await accessService.RequireAsync(account, ct);
        var number = BookingInvoiceRules.InvoiceNumber(request);
        var bookingId = ResourceId.Parse(rawId, "id");
        var row = await repository.FindDetailAsync(bookingId, ct);
        if (row is null || !access.View.Covers(row.SellingBranchId)) throw ApiException.NotFound(NotFound);
        if (Refusal(row) is { } refusal) throw ApiException.Conflict(refusal);
        var audit = await accessService.AuditAsync(access, AuditActions.BookingInvoice, AuditEntities.Booking,
            ResourceId.Format(bookingId), row.SellingBranchId,
            $"Ghi hóa đơn VAT số {number} cho đơn {row.Summary.Code}",
            [new AuditChange("invoice_number", null, number)], ct);
        if (!await repository.IssueInvoiceAsync(bookingId, number, audit, ct))
            throw ApiException.Conflict("Đơn vừa được cập nhật, vui lòng tải lại.");
        return await bookings.GetAsync(account, rawId, ct);
    }

    /// <summary>Null when the invoice may be recorded now.</summary>
    public static string? Refusal(BookingDetailRow row)
    {
        if (row.Invoice is null) return "Khách chưa yêu cầu xuất hóa đơn cho đơn này.";
        if (row.Invoice.IssuedAt is not null) return "Hóa đơn của đơn này đã được ghi.";
        return row.Summary.ItemStatus is BookingItemStatus.Confirmed or BookingItemStatus.Completed
            ? null
            : "Chỉ xuất hóa đơn cho đơn đã thanh toán.";
    }
}
