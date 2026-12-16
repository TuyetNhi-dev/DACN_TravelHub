using TravelHub.Api.Features.Admin.Audit;
using TravelHub.Api.Features.Bookings;
using TravelHub.Api.Features.Tours;

namespace TravelHub.Api.Features.Admin.Departures;

/// <summary>
/// The trip is over: in ONE transaction the departure becomes completed and every confirmed order on it becomes
/// completed too, one audit row each, so staff no longer close the orders one by one. Orders in any other state are
/// left as they are; nothing is refunded and no seat moves.
/// </summary>
public sealed class DepartureCompletion(BookingRepository bookings, ILogger<DepartureCompletion> logger)
{
    /// <param name="orderAudit">Audit row for one completed order.</param>
    /// <returns>False when the departure changed status meanwhile.</returns>
    public async Task<bool> CompleteAsync(ulong departureId, string fromStatus, AuditEntry departureAudit,
        Func<LockedItem, Task<AuditEntry>> orderAudit, CancellationToken ct)
    {
        await using var session = await bookings.BeginWriteAsync(ct);
        if (!await session.SetDepartureStatusAsync(departureId, fromStatus, DepartureStatus.Completed, ct))
            return false;
        var completed = 0;
        foreach (var bookingId in await session.ListLiveDepartureBookingsAsync(departureId, ct))
        {
            var item = await session.LockItemAsync(bookingId, ct);
            if (item?.Status != BookingItemStatus.Confirmed) continue;
            await BookingLifecycle.TransitionAsync(session, item, BookingItemStatus.Completed, null, ct);
            await session.WriteAuditAsync(await orderAudit(item), ct);
            completed++;
        }
        await session.WriteAuditAsync(departureAudit, ct);
        await session.CommitAsync(ct);
        logger.LogInformation("Departure {DepartureId} completed with {Orders} orders", departureId, completed);
        return true;
    }
}
