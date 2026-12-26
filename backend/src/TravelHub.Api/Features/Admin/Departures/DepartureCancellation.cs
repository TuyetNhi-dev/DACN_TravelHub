using MySqlConnector;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Features.Admin.Audit;
using TravelHub.Api.Features.Bookings;
using TravelHub.Api.Features.Tours;

namespace TravelHub.Api.Features.Admin.Departures;

/// <summary>
/// The company cancels a departure: in ONE transaction the departure is cancelled, every unpaid hold on it is
/// cancelled and every paid order is cancelled with a 100% refund (the customer is not at fault, so neither the fee
/// table nor a "giá ưu đãi" flag applies). Seats go back through BookingLifecycle.CloseAsync, exactly once.
/// </summary>
public sealed class DepartureCancellation(BookingRepository bookings, BookingEmailNotifier emails,
    ILogger<DepartureCancellation> logger)
{
    private const int Deadlock = 1213;

    /// <param name="orderAudit">Audit row for one order, told whether it was paid (and so refunded).</param>
    /// <returns>False when the departure changed status meanwhile.</returns>
    public async Task<bool> CancelAsync(ulong departureId, string fromStatus, string reason, AuditEntry departureAudit,
        Func<LockedItem, bool, Task<AuditEntry>> orderAudit, CancellationToken ct)
    {
        IReadOnlyList<ClosedOrder>? closed;
        try
        {
            closed = await RunAsync(departureId, fromStatus, reason, departureAudit, orderAudit, ct);
        }
        catch (MySqlException error) when (error.Number == Deadlock)
        {
            // A hold expiring at this very moment locks the same rows the other way round; nothing was committed.
            throw ApiException.Conflict("Lịch đang có đơn được cập nhật, vui lòng thử hủy lại.");
        }
        if (closed is null) return false;
        // After the commit: each customer learns why and what comes back (unpaid holds: nothing).
        foreach (var (bookingId, refund) in closed) await emails.SendCancelledAsync(bookingId, refund, reason, ct);
        return true;
    }

    /// <returns>The orders closed, with the refund owed (null: never paid); null when the departure moved.</returns>
    private async Task<IReadOnlyList<ClosedOrder>?> RunAsync(ulong departureId, string fromStatus, string reason,
        AuditEntry departureAudit, Func<LockedItem, bool, Task<AuditEntry>> orderAudit, CancellationToken ct)
    {
        await using var session = await bookings.BeginWriteAsync(ct);
        if (!await session.CancelDepartureAsync(departureId, fromStatus, DepartureStatus.Cancelled, reason, ct))
            return null;
        var refundReason = RefundReasons.DepartureCancelled(reason);
        var closed = new List<ClosedOrder>();
        var refunded = 0;
        foreach (var bookingId in await session.ListLiveDepartureBookingsAsync(departureId, ct))
        {
            var item = await session.LockItemAsync(bookingId, ct);
            if (item is null || item.Status is not (BookingItemStatus.Pending or BookingItemStatus.Confirmed)) continue;
            var paid = item.Status == BookingItemStatus.Confirmed;
            await BookingLifecycle.CloseAsync(session, item, BookingItemStatus.Cancelled, ct);
            if (paid && item.Total > 0)
            {
                // The company cancelled: a full refund is the rule, not a waiver.
                await session.InsertRefundAsync(item.BookingId, item.ItemId, item.Total, refundReason, item.Total,
                    departureAudit.ActorId, ct);
                refunded++;
            }
            await session.WriteAuditAsync(await orderAudit(item, paid), ct);
            closed.Add(new ClosedOrder(item.BookingId, paid ? item.Total : null));
        }
        await session.WriteAuditAsync(departureAudit, ct);
        await session.CommitAsync(ct);
        logger.LogInformation("Departure {DepartureId} cancelled: {Orders} orders closed, {Refunds} refunds queued",
            departureId, closed.Count, refunded);
        return closed;
    }

    /// <param name="Refund">Owed back in full; null for an unpaid hold.</param>
    private sealed record ClosedOrder(ulong BookingId, decimal? Refund);
}
