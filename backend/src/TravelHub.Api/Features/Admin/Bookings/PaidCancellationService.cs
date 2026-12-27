using Microsoft.Extensions.Options;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Common.Http;
using TravelHub.Api.Common.Time;
using TravelHub.Api.Configuration;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Admin.Audit;
using TravelHub.Api.Features.Auth;
using TravelHub.Api.Features.Bookings;

namespace TravelHub.Api.Features.Admin.Bookings;

/// <summary>
/// Cancels a paid order for its customer: branch managers and admins of the selling branch (nationwide for hotel
/// and flight orders). Seats go back, the refund is queued and the log row is written in one transaction.
/// Checks: role (403), form (400), the order (404 / 403 outside the managed scope), its state (409), the amount.
/// </summary>
public sealed class PaidCancellationService(AdminAccessService accessService, BookingRepository repository,
    AdminBookingService bookings, VietnamClock clock, IOptions<BookingOptions> options,
    BookingEmailNotifier emails, ILogger<PaidCancellationService> logger)
{
    private const string NotFound = "Không tìm thấy đơn đặt chỗ.";

    public async Task<BookingDetailDto> CancelAsync(Account account, string rawId, PaidCancelRequest request,
        CancellationToken ct)
    {
        var access = await accessService.RequireManagerAsync(account, ct);
        var form = PaidCancellationRules.Form(request);
        var bookingId = ResourceId.Parse(rawId, "id");
        var today = clock.Today;
        await using (var session = await repository.BeginWriteAsync(ct))
        {
            var item = await session.LockItemAsync(bookingId, ct) ?? throw ApiException.NotFound(NotFound);
            AdminAccessService.EnsureCanManage(access, item.SellingBranchId, NotFound);
            if (PaidCancellationRules.Refusal(item.Status, item.StartDate, today) is { } refusal)
                throw ApiException.Conflict(refusal);
            // A deposit order refunds at most what was paid toward it (total − still owed).
            PaidCancellationRules.CheckAmount(form.RefundAmount,
                CancellationPolicy.PaidTowardOrder(item.SettlementValue, item.BalanceDue),
                PaidCancellationRules.MinimumRefund(item.ServiceType, Quote(item, today)));
            await BookingLifecycle.CloseAsync(session, item, BookingItemStatus.Cancelled, ct);
            if (form.RefundAmount > 0)
                await session.InsertRefundAsync(item.BookingId, item.ItemId, form.RefundAmount,
                    PaidCancellationRules.RefundReason(form.Reason), Quote(item, today)?.RefundAmount, access.UserId,
                    ct);
            await session.WriteAuditAsync(await accessService.AuditAsync(access, AuditActions.BookingCancel,
                AuditEntities.Booking, ResourceId.Format(bookingId), item.SellingBranchId,
                $"Hủy đơn đã thanh toán #{bookingId}, hoàn {form.RefundAmount:0} đ. Lý do: {form.Reason}",
                [new AuditChange("status", item.Status, BookingItemStatus.Cancelled)], ct), ct);
            await session.CommitAsync(ct);
        }
        logger.LogInformation("Paid booking {BookingId} cancelled by operator {OperatorId}", bookingId,
            account.User.Id);
        // The staff reason is an internal note (e.g. a waived fee); the customer gets the amount, not the note.
        await emails.SendCancelledAsync(bookingId, form.RefundAmount, null, ct);
        return await bookings.GetAsync(account, rawId, ct);
    }

    /// <summary>The fee-table quote a paid tour gets today (null for hotels and flights).</summary>
    public CancellationQuoteDto? Quote(LockedItem item, DateOnly today) =>
        item.ServiceType == ServiceType.Tour && item.StartDate is { } start
            ? CancellationPolicy.Quote(item.SettlementValue,
                CancellationPolicy.PaidTowardOrder(item.SettlementValue, item.BalanceDue),
                start, today, item.NonRefundable, options.Value.EffectiveCancellationTiers)
            : null;
}
