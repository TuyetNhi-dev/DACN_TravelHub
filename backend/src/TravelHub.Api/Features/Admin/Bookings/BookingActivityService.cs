using MySqlConnector;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Common.Http;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Admin.Audit;
using TravelHub.Api.Features.Auth;
using TravelHub.Api.Features.Bookings;

namespace TravelHub.Api.Features.Admin.Bookings;

/// <summary>
/// The order's payments, status history and internal notes. Same visibility as the order itself: an order outside
/// the operator's scope answers 404, as on GET /api/admin/bookings/{id}.
/// </summary>
public sealed class BookingActivityService(AdminAccessService accessService, BookingActivityRepository repository,
    BookingEmailNotifier emails)
{
    private const string NotFound = "Không tìm thấy đơn đặt chỗ.";
    private const int DuplicateKeyError = 1062;

    public async Task<BookingActivityDto> GetAsync(Account account, string rawId, CancellationToken ct)
    {
        var (_, owner, id) = await VisibleAsync(account, rawId, ct);
        return await repository.ReadAsync(owner, id, ct);
    }

    public async Task<BookingActivityDto> AddNoteAsync(Account account, string rawId, BookingNoteRequest request,
        CancellationToken ct)
    {
        // Role first (403), then the text (400), then whether the order is visible (404).
        await accessService.RequireAsync(account, ct);
        var text = BookingNoteRules.Validate(request);
        var (access, owner, id) = await VisibleAsync(account, rawId, ct);
        var audit = await accessService.AuditAsync(access, AuditActions.BookingNote, AuditEntities.Booking,
            ResourceId.Format(id), owner.SellingBranchId, $"Thêm ghi chú nội bộ cho đơn {owner.Code}", null, ct);
        await repository.AddNoteAsync(id, access.UserId, text, audit, ct);
        return await repository.ReadAsync(owner, id, ct);
    }

    /// <summary>
    /// A branch manager or admin closes a pending VNPAY refund after refunding (or failing to refund) on the portal.
    /// Role first (403), then the input (400), then the order (404 outside the view, 403 outside the managed scope).
    /// </summary>
    public async Task<BookingActivityDto> ResolveRefundAsync(Account account, string rawId, string rawRefundId,
        ResolveRefundRequest request, CancellationToken ct)
    {
        await accessService.RequireManagerAsync(account, ct);
        var resolution = RefundResolutionRules.Validate(request);
        var (access, owner, id) = await VisibleAsync(account, rawId, ct);
        AdminAccessService.EnsureCanManage(access, owner.SellingBranchId, NotFound);
        var refundId = ResourceId.Parse(rawRefundId, "refundId");
        var refund = await repository.FindRefundAsync(id, refundId, ct)
            ?? throw ApiException.NotFound("Không tìm thấy khoản hoàn tiền của đơn này.");
        if (resolution.Status == RefundStatus.Succeeded)
            RefundApprovalRules.EnsureCanMarkRefunded(refund.Amount, refund.PolicyAmount, refund.CreatedBy,
                access.UserId);
        var audit = await accessService.AuditAsync(access, AuditActions.BookingRefund, AuditEntities.Booking,
            ResourceId.Format(id), owner.SellingBranchId, RefundResolutionRules.Summary(owner.Code, refund.Amount,
                resolution), [new AuditChange("refund_status", refund.Status, resolution.Status)], ct);
        bool resolved;
        try
        {
            resolved = await repository.ResolveRefundAsync(id, refundId, resolution, access.UserId, audit, ct);
        }
        catch (MySqlException ex) when (ex.Number == DuplicateKeyError)
        {
            throw ApiException.Conflict("Mã giao dịch hoàn này đã được ghi cho một khoản hoàn khác.");
        }
        if (!resolved) throw ApiException.Conflict("Khoản hoàn này đã được xử lý trước đó.");
        // A failed refund is followed up by staff; only money actually sent back is announced.
        if (resolution.Status == RefundStatus.Succeeded) await emails.SendRefundCompletedAsync(id, refund.Amount, ct);
        return await repository.ReadAsync(owner, id, ct);
    }

    /// <summary>
    /// "Tạo lại khoản hoàn" for a failed refund (managers of the selling branch): a new pending refund of the same
    /// amount, linked to the old one; refused when the payment's refunds would pass what it collected.
    /// </summary>
    public async Task<BookingActivityDto> RetryRefundAsync(Account account, string rawId, string rawRefundId,
        CancellationToken ct)
    {
        await accessService.RequireManagerAsync(account, ct);
        var (access, owner, id) = await VisibleAsync(account, rawId, ct);
        AdminAccessService.EnsureCanManage(access, owner.SellingBranchId, NotFound);
        var refundId = ResourceId.Parse(rawRefundId, "refundId");
        var refund = await repository.FindRefundAsync(id, refundId, ct)
            ?? throw ApiException.NotFound("Không tìm thấy khoản hoàn tiền của đơn này.");
        var audit = await accessService.AuditAsync(access, AuditActions.BookingRefund, AuditEntities.Booking,
            ResourceId.Format(id), owner.SellingBranchId,
            RefundResolutionRules.RetrySummary(owner.Code, refund.Amount, refundId),
            [new AuditChange("refund_retry_of", null, ResourceId.Format(refundId))], ct);
        bool created;
        try
        {
            created = await repository.RetryRefundAsync(id, refundId, access.UserId, audit, ct);
        }
        catch (MySqlException ex) when (ex.Number == DuplicateKeyError)
        {
            throw ApiException.Conflict("Khoản hoàn này đã được tạo lại trước đó.");
        }
        if (!created) throw ApiException.Conflict("Chỉ tạo lại được khoản hoàn đã thất bại.");
        return await repository.ReadAsync(owner, id, ct);
    }

    private async Task<(AdminAccess Access, BookingOwnerRow Owner, ulong Id)> VisibleAsync(Account account,
        string rawId, CancellationToken ct)
    {
        var access = await accessService.RequireAsync(account, ct);
        var id = ResourceId.Parse(rawId, "id");
        var owner = await repository.FindAsync(id, ct);
        if (owner is null || !access.View.Covers(owner.SellingBranchId)) throw ApiException.NotFound(NotFound);
        return (access, owner, id);
    }
}
