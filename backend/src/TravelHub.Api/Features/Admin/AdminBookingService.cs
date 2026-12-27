using Microsoft.Extensions.Options;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Common.Http;
using TravelHub.Api.Common.Time;
using TravelHub.Api.Configuration;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Admin.Audit;
using TravelHub.Api.Features.Admin.Bookings;
using TravelHub.Api.Features.Auth;
using TravelHub.Api.Features.Bookings;

namespace TravelHub.Api.Features.Admin;

public sealed record ConfirmBookingRequest(string? SupplierConfirmationCode);

/// <param name="From">First Vietnamese day the order was placed on (inclusive).</param>
/// <param name="To">Last Vietnamese day the order was placed on (inclusive).</param>
/// <param name="Q">Exact booking code, or part of the customer's name, email or phone.</param>
/// <param name="Invoice">"pending": paid orders whose company invoice is still to be issued.</param>
/// <param name="Balance">"due_soon" (deposit balance due within 3 days) or "overdue" (BalanceFilter).</param>
public sealed record AdminBookingQuery(string? Status, string? ServiceType, string? Scope, DateOnly? From = null,
    DateOnly? To = null, string? BranchId = null, string? Q = null, string? Invoice = null, string? Balance = null);

/// <summary>
/// Operator back-office for orders. Every operator handles the orders sold by a branch of their scope; orders
/// without a branch (online hotels and flights) belong to the global scope only. Out-of-scope orders answer 404.
/// </summary>
public sealed class AdminBookingService(BookingRepository repository, AdminAccessService accessService,
    VietnamClock clock, IOptions<BookingOptions> options, BookingEmailNotifier emails,
    ILogger<AdminBookingService> logger)
{
    public const int MaxSearchLength = 100;
    public const string InvoicePendingFilter = "pending";

    public async Task<IReadOnlyList<BookingSummaryDto>> ListAsync(Account operatorAccount, AdminBookingQuery query,
        CancellationToken ct)
    {
        var (_, selected) = await accessService.SelectAsync(operatorAccount, query.Scope, ct);
        var errors = new ValidationErrors();
        errors.AddIf(query.Status is not null && !BookingItemStatus.All.Contains(query.Status), "status",
            "Trạng thái lọc không hợp lệ.");
        errors.AddIf(query.ServiceType is not null && !ServiceType.All.Contains(query.ServiceType), "serviceType",
            "Loại dịch vụ không hợp lệ.");
        errors.AddIf(query.From > query.To, "to", "Ngày kết thúc phải từ ngày bắt đầu trở đi.");
        errors.AddIf(query.BranchId is not null && !ResourceId.TryParse(query.BranchId, out _), "branchId",
            "Mã chi nhánh sai.");
        errors.AddIf(query.Q?.Length > MaxSearchLength, "q", $"Từ khóa tối đa {MaxSearchLength} ký tự.");
        errors.AddIf(query.Invoice is not (null or InvoicePendingFilter), "invoice", "Bộ lọc hóa đơn không hợp lệ.");
        errors.AddIf(query.Balance is not null && !BalanceFilter.All.Contains(query.Balance), "balance",
            "Bộ lọc hạn trả không hợp lệ.");
        errors.ThrowIfAny();
        var text = string.IsNullOrWhiteSpace(query.Q) ? null : query.Q.Trim();
        return await repository.ListForStaffAsync(new StaffBookingFilter(query.Status, query.ServiceType, selected,
            query.From is { } from ? VietnamClock.StartOfDayUtc(from) : null,
            query.To is { } to ? VietnamClock.StartOfDayUtc(to.AddDays(1)) : null,
            query.BranchId is null ? null : ResourceId.Parse(query.BranchId, "branchId"), text,
            InvoicePending: query.Invoice == InvoicePendingFilter, Balance: query.Balance, NowUtc: clock.UtcNow), ct);
    }

    /// <summary>
    /// Staff withdraw an order that is not paid yet (held seats go back exactly once). Paid orders need the refund
    /// process, which this version does not run, so they are refused here.
    /// </summary>
    public async Task<BookingDetailDto> CancelAsync(Account operatorAccount, string rawId,
        StaffReasonRequest request, CancellationToken ct)
    {
        var reason = StaffReasonRules.Valid(request.Reason);
        var detail = await ChangeAsync(operatorAccount, rawId, AuditActions.BookingCancel, "Hủy đơn",
            async (session, item) =>
        {
            if (!BookingItemStatus.Open.Contains(item.Status))
                throw ApiException.Conflict("Chỉ hủy được đơn chưa thanh toán. Đơn đã thanh toán cần xử lý hoàn tiền.");
            await BookingLifecycle.CloseAsync(session, item, BookingItemStatus.Cancelled, ct);
            return BookingItemStatus.Cancelled;
        }, ct, reason);
        // Unpaid, so nothing is owed back.
        await emails.SendCancelledAsync(ResourceId.Parse(rawId, "id"), null, reason, ct);
        return detail;
    }

    public async Task<BookingDetailDto> GetAsync(Account operatorAccount, string rawId, CancellationToken ct)
    {
        var access = await accessService.RequireAsync(operatorAccount, ct);
        var row = await repository.FindDetailAsync(ResourceId.Parse(rawId, "id"), ct);
        if (row is null || !access.View.Covers(row.SellingBranchId)) throw NotFound();
        return BookingMapper.ToDetail(row, canCancel: false, canPay: false, includeCustomer: true, PaidTourQuote(row));
    }

    private static decimal Value(BookingSummaryDto summary) => CancellationPolicy.SettlementValue(
        summary.Payment?.Plan ?? PaymentPlan.Full, summary.Total, summary.Payment?.OrderValue);

    /// <summary>The fee-table refund staff start from when cancelling a paid tour that has not left yet.</summary>
    private CancellationQuoteDto? PaidTourQuote(BookingDetailRow row)
    {
        var summary = row.Summary;
        var today = clock.Today;
        return BookingLifecycle.CustomerCanCancelPaid(summary.ServiceType, summary.ItemStatus, summary.StartDate, today)
            ? CancellationPolicy.Quote(Value(summary),
                CancellationPolicy.PaidTowardOrder(Value(summary), summary.Payment?.BalanceDue ?? 0),
                summary.StartDate!.Value, today, row.Snapshot?.NonRefundable ?? false,
                options.Value.EffectiveCancellationTiers)
            : null;
    }

    /// <summary>
    /// The partner confirmed: the customer gets Booking:PartnerPaymentHours to pay (bookings.payment_due_at, set in
    /// the same transaction), after which the hold-expiry job cancels the order once.
    /// </summary>
    public async Task<BookingDetailDto> ConfirmAsync(Account operatorAccount, string rawId,
        ConfirmBookingRequest request, CancellationToken ct)
    {
        var due = clock.UtcNow + options.Value.PartnerPaymentWindow;
        var detail = await ChangeAsync(operatorAccount, rawId, AuditActions.BookingConfirm, "Xác nhận đối tác cho đơn",
            async (session, item) =>
        {
            if (item.HoldsSeats)
                throw ApiException.Conflict("Đơn giữ chỗ được xác nhận tự động khi khách thanh toán trong hạn.");
            if (!BookingLifecycle.StaffCanConfirm(item.HoldsSeats, item.Status))
                throw ApiException.Conflict("Đơn không ở trạng thái chờ đối tác xác nhận.");
            var code = ValidConfirmationCode(request.SupplierConfirmationCode);
            await BookingLifecycle.TransitionAsync(session, item, BookingItemStatus.AwaitingPayment, code, ct);
            await session.SetPaymentDueAsync(item.BookingId, due, ct);
            return BookingItemStatus.AwaitingPayment;
        }, ct);
        await emails.SendPartnerConfirmedAsync(ResourceId.Parse(rawId, "id"), ct);
        return detail;
    }

    /// <summary>The partner refused (or the seat hold cannot be kept): the reason is audited and emailed.</summary>
    public async Task<BookingDetailDto> RejectAsync(Account operatorAccount, string rawId,
        StaffReasonRequest request, CancellationToken ct)
    {
        var reason = StaffReasonRules.Valid(request.Reason);
        var holdsSeats = false;
        var detail = await ChangeAsync(operatorAccount, rawId, AuditActions.BookingReject, "Từ chối đơn",
            async (session, item) =>
        {
            if (item.Status != BookingLifecycle.RejectableStatus(item.HoldsSeats))
                throw ApiException.Conflict("Chỉ từ chối được đơn đang chờ xác nhận.");
            holdsSeats = item.HoldsSeats;
            var status = BookingLifecycle.RejectedStatus(item.HoldsSeats);
            await BookingLifecycle.CloseAsync(session, item, status, ct);
            return status;
        }, ct, reason);
        var bookingId = ResourceId.Parse(rawId, "id");
        if (holdsSeats) await emails.SendCancelledAsync(bookingId, null, reason, ct);
        else await emails.SendPartnerRejectedAsync(bookingId, reason, ct);
        return detail;
    }

    public Task<BookingDetailDto> CompleteAsync(Account operatorAccount, string rawId, CancellationToken ct) =>
        ChangeAsync(operatorAccount, rawId, AuditActions.BookingComplete, "Hoàn tất đơn", async (session, item) =>
        {
            if (!BookingLifecycle.CanComplete(item, clock.Today))
                throw ApiException.Conflict("Chỉ hoàn tất được đơn đã xác nhận và đã qua ngày sử dụng dịch vụ.");
            await BookingLifecycle.TransitionAsync(session, item, BookingItemStatus.Completed, null, ct);
            return BookingItemStatus.Completed;
        }, ct);

    /// <param name="change">Applies the transition and returns the item's new status.</param>
    /// <param name="reason">Staff's reason, appended to the audit summary (cancel, reject).</param>
    private async Task<BookingDetailDto> ChangeAsync(Account operatorAccount, string rawId, string action,
        string verb, Func<BookingWriteSession, LockedItem, Task<string>> change, CancellationToken ct,
        string? reason = null)
    {
        var access = await accessService.RequireAsync(operatorAccount, ct);
        var bookingId = ResourceId.Parse(rawId, "id");
        await using (var session = await repository.BeginWriteAsync(ct))
        {
            var item = await session.LockItemAsync(bookingId, ct);
            if (item is null || !access.View.Covers(item.SellingBranchId)) throw NotFound();
            var status = await change(session, item);
            await session.WriteAuditAsync(await accessService.AuditAsync(access, action, AuditEntities.Booking,
                ResourceId.Format(bookingId), item.SellingBranchId,
                reason is null ? $"{verb} #{bookingId}" : $"{verb} #{bookingId}. Lý do: {reason}",
                [new AuditChange("status", item.Status, status)], ct), ct);
            await session.CommitAsync(ct);
        }
        logger.LogInformation("Booking {BookingId} {Action} by operator {OperatorId}",
            bookingId, action, operatorAccount.User.Id);
        return await GetAsync(operatorAccount, rawId, ct);
    }

    /// <summary>Only partner services are confirmed by staff, and they must carry the partner's reference.</summary>
    private static string ValidConfirmationCode(string? raw)
    {
        var code = string.IsNullOrWhiteSpace(raw) ? null : raw.Trim();
        var errors = new ValidationErrors();
        errors.AddIf(code is null, "supplierConfirmationCode",
            "Vui lòng nhập mã xác nhận của đối tác.");
        errors.AddIf(code?.Length > BookingLimits.MaxConfirmationCodeLength, "supplierConfirmationCode",
            "Mã xác nhận tối đa 120 ký tự.");
        errors.ThrowIfAny();
        return code!;
    }

    private static ApiException NotFound() => ApiException.NotFound("Không tìm thấy đơn đặt chỗ.");
}
