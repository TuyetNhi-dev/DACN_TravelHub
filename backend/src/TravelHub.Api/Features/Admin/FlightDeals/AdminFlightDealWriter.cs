using TravelHub.Api.Data;
using TravelHub.Api.Features.Admin.Audit;

namespace TravelHub.Api.Features.Admin.FlightDeals;

/// <summary>
/// Changes to one flight quote. The row is locked before the rules see it, so a customer holding the last deal
/// seats at the same moment cannot slip under a smaller allotment: booking holds update the same row.
/// </summary>
public sealed class AdminFlightDealWriter(MySqlConnectionFactory connections)
{
    /// <param name="check">Sees the locked row and throws to refuse the change.</param>
    /// <param name="setSql">"column = @value, …" written in code, never from input.</param>
    /// <returns>False when the quote does not exist.</returns>
    public Task<bool> ChangeAsync(ulong id, Action<FlightOfferState> check, string setSql, (string, object?) value,
        Func<FlightOfferState, AuditEntry> audit, CancellationToken ct) =>
        connections.InTransactionAsync(async tx =>
        {
            FlightOfferState? state;
            await using (var read = tx.Command("""
                SELECT o.allotment_seats, o.sold_seats, f.depart_at
                FROM flight_offers o JOIN flights f ON f.id = o.flight_id
                WHERE o.id = @id FOR UPDATE OF o
                """, ("@id", id)))
            {
                state = await read.ReadSingleAsync(r => new FlightOfferState(r.GetNullableInt("allotment_seats"),
                    r.GetInt32("sold_seats"), r.GetUtcDateTime("depart_at")), ct);
            }
            if (state is null) return false;
            check(state);
            // updated_at tells customers how fresh the PRICE is; seats, pinning and status do not refresh it.
            await tx.ExecuteAsync($"UPDATE flight_offers SET {setSql}, updated_at = updated_at WHERE id = @id", ct,
                ("@id", id), value);
            await AuditLogWriter.WriteAsync(tx.Connection, tx.Inner, audit(state), ct);
            return true;
        }, ct);
}
