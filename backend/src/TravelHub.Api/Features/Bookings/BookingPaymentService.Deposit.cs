using TravelHub.Api.Common.Http;
using TravelHub.Api.Features.Admin.Audit;

namespace TravelHub.Api.Features.Bookings;

/// <summary>"Đặt cọc": recording each payment of a deposit order, the balance deadline and the one reminder.</summary>
public sealed partial class BookingPaymentService
{
    /// <summary>A balance VNPAY page stays open this long, never past the balance deadline.</summary>
    private static readonly TimeSpan BalancePaymentWindow = TimeSpan.FromMinutes(15);
    private const string OverdueBalanceReason = "Quá hạn thanh toán phần còn lại của đơn đặt cọc";

    public static DateTime BalanceDeadline(DateTime balanceDueAt, DateTime nowUtc) =>
        balanceDueAt < nowUtc + BalancePaymentWindow ? balanceDueAt : nowUtc + BalancePaymentWindow;

    /// <summary>
    /// After a payment row was written: a full payment or a deposit confirms the order (seats were held already); a
    /// deposit starts the balance with its deadline; the balance clears what is owed (compare-and-set).
    /// </summary>
    private async Task RecordPaidAsync(BookingWriteSession session, LockedItem item, string purpose,
        CancellationToken ct)
    {
        if (purpose == PaymentPurpose.Balance)
        {
            if (!await session.SetBalanceAsync(item.BookingId, item.BalanceDue, 0, null, ct))
                throw Common.Errors.ApiException.Conflict("Đơn vừa được cập nhật. Vui lòng tải lại.");
            return;
        }
        await BookingLifecycle.TransitionAsync(session, item, BookingItemStatus.Confirmed, null, ct);
        if (purpose == PaymentPurpose.Deposit && item.StartDate is { } departure)
            await session.StartBalanceAsync(item.BookingId, item.Total - item.DepositAmount!.Value,
                DepositRules.DueAtUtc(departure, options.Value.Deposit), ct);
    }

    /// <summary>
    /// Deposit orders still owing after their deadline: cancelled once each under the ordinary cancellation policy
    /// (fee on the tour value, refund of what was paid over it), seats given back, a system audit line, an email.
    /// </summary>
    private async Task<int> ExpireOverdueBalancesAsync(CancellationToken ct)
    {
        var cancelled = 0;
        foreach (var bookingId in await repository.ListOverdueBalancesAsync(clock.UtcNow, ct))
        {
            decimal refund;
            await using (var session = await repository.BeginWriteAsync(ct))
            {
                var item = await session.LockItemAsync(bookingId, ct);
                // Re-checked under the lock: the balance may have been paid since the list was read.
                if (item?.StartDate is not { } departure
                    || !DepositRules.IsBalanceOverdue(item.Status, item.BalanceDue, item.BalanceDueAt, clock.UtcNow))
                    continue;
                var quote = CancellationPolicy.Quote(item.SettlementValue,
                    CancellationPolicy.PaidTowardOrder(item.SettlementValue, item.BalanceDue), departure, clock.Today,
                    item.NonRefundable, options.Value.EffectiveCancellationTiers);
                refund = quote.RefundAmount;
                await BookingLifecycle.CloseAsync(session, item, BookingItemStatus.Cancelled, ct);
                if (refund > 0)
                    await session.InsertRefundAsync(item.BookingId, item.ItemId, refund,
                        $"{OverdueBalanceReason}: {CancellationPolicy.RefundReason(quote)}", refund, null, ct);
                await session.WriteAuditAsync(OverdueAudit(item, quote), ct);
                await session.CommitAsync(ct);
            }
            logger.LogInformation("Deposit booking {BookingId} cancelled: balance overdue, refund {Refund}", bookingId,
                refund);
            await emails.SendCancelledAsync(bookingId, refund, OverdueBalanceReason, ct);
            cancelled++;
        }
        return cancelled;
    }

    private static AuditEntry OverdueAudit(LockedItem item, CancellationQuoteDto quote) => new(null,
        AuditActions.BookingCancel, AuditEntities.Booking, ResourceId.Format(item.BookingId), item.SellingBranchId, null,
        $"Hệ thống tự hủy đơn #{item.BookingId}: quá hạn thanh toán phần còn lại {item.BalanceDue:0} đ; phí "
        + $"{quote.FeePercent}% = {quote.Fee:0} đ, hoàn {quote.RefundAmount:0} đ.",
        [new AuditChange("status", item.Status, BookingItemStatus.Cancelled)]);

    /// <summary>The one balance reminder per order (flag set before sending, so two sweeps never both send).</summary>
    public async Task<int> SendBalanceRemindersAsync(CancellationToken ct)
    {
        if (!options.Value.Deposit.ReminderEnabled) return 0;
        var sent = 0;
        foreach (var bookingId in await repository.ListBalanceRemindersDueAsync(clock.UtcNow,
                     options.Value.Deposit.ReminderDaysBefore, ct))
        {
            await using (var session = await repository.BeginWriteAsync(ct))
            {
                if (!await session.MarkBalanceReminderAsync(bookingId, clock.UtcNow, ct)) continue;
                await session.CommitAsync(ct);
            }
            if (await emails.SendBalanceReminderAsync(bookingId, ct)) sent++;
        }
        return sent;
    }
}
