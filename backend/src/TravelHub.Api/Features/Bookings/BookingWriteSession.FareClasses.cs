using TravelHub.Api.Data;
using TravelHub.Api.Features.RevenueManagement;

namespace TravelHub.Api.Features.Bookings;

/// <summary>Seats and date of a departure, read before a class is chosen for an order.</summary>
public sealed record DepartureSeats(int Capacity, int ReservedSeats, DateOnly DepartureDate)
{
    public int SeatsLeft => Math.Max(0, Capacity - ReservedSeats);
}

public sealed partial class BookingWriteSession
{
    /// <summary>
    /// Locks the departure row FOR UPDATE (when <paramref name="forUpdate"/>) before the class is chosen, so two
    /// orders for the last seats choose one after the other and never pass a limit together. It is the row the seat
    /// update takes next anyway: departure first, order after, as before.
    /// </summary>
    public async Task<DepartureSeats?> ReadDepartureSeatsAsync(ulong departureId, bool forUpdate, CancellationToken ct)
    {
        await using var command = Command(
            "SELECT capacity, reserved_seats, departure_date FROM tour_departures WHERE id = @id"
            + (forUpdate ? " FOR UPDATE" : ""));
        command.Parameters.AddWithValue("@id", departureId);
        return await command.ReadSingleAsync(r => new DepartureSeats(r.GetInt32("capacity"),
            r.GetInt32("reserved_seats"), r.GetDateOnly("departure_date")), ct);
    }

    public Task<Dictionary<ulong, IReadOnlyList<DepartureFareClass>>> ReadFareClassesAsync(
        IReadOnlyCollection<ulong> departureIds, CancellationToken ct) =>
        FareClassSql.ReadAsync(connection, transaction, departureIds, ct);

    /// <summary>Written only when seats are sold by class, so the order insert stays as it was otherwise.</summary>
    public async Task SetFareClassAsync(ulong bookingId, string fareClass, CancellationToken ct)
    {
        await using var command = Command("UPDATE bookings SET fare_class = @class WHERE id = @id");
        command.Parameters.AddWithValue("@class", fareClass);
        command.Parameters.AddWithValue("@id", bookingId);
        await command.ExecuteNonQueryAsync(ct);
    }
}
