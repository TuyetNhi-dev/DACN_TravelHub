using System.Text.Json;
using TravelHub.Api.Data;

namespace TravelHub.Api.Features.Bookings;

/// <summary>A traveller on the order: still there, and whether they already checked in.</summary>
public sealed record OrderPassengerRow(ulong Id, string FullName, string Type, bool CheckedIn);

/// <summary>A change to a paid tour order (booking_changes, migration 029).</summary>
public sealed record NewBookingChange(ulong BookingId, string Type, int SeatsDelta, decimal AmountDelta,
    decimal Fee, ulong? RefundId, string Summary, string? Reason, ulong? CreatedBy);

public static class BookingChangeType
{
    public const string PartialCancel = "partial_cancel";
    public const string DateChange = "date_change";
}

/// <summary>
/// Changes to a paid tour order after booking (plan-biz-6): every statement repeats the condition it relies on, so
/// a concurrent change makes it touch no row and the caller rolls the whole transaction back.
/// </summary>
public sealed partial class BookingWriteSession
{
    /// <summary>Travellers still on the item, locked until commit so two staff cannot remove the same one.</summary>
    public async Task<IReadOnlyList<OrderPassengerRow>> LockActivePassengersAsync(ulong itemId, CancellationToken ct)
    {
        await using var command = Command("""
            SELECT p.id, p.full_name, p.passenger_type,
                EXISTS (SELECT 1 FROM passenger_check_ins c WHERE c.passenger_id = p.id) AS checked_in
            FROM booking_passengers p WHERE p.booking_item_id = @item AND p.cancelled_at IS NULL
            ORDER BY p.id FOR UPDATE
            """);
        command.Parameters.AddWithValue("@item", itemId);
        return await command.ReadAllAsync(r => new OrderPassengerRow(r.GetUInt64("id"), r.GetString("full_name"),
            r.GetString("passenger_type"), r.GetBoolean("checked_in")), ct);
    }

    /// <summary>Marks the travellers cancelled; false unless each was still on the order, not checked in.</summary>
    public async Task<bool> CancelPassengersAsync(ulong itemId, IReadOnlyList<ulong> passengerIds, ulong actorId,
        CancellationToken ct)
    {
        var names = passengerIds.Select((_, i) => "@p" + i).ToList();
        await using var command = Command($"""
            UPDATE booking_passengers p SET p.cancelled_at = UTC_TIMESTAMP(6), p.cancelled_by_user_id = @actor
            WHERE p.booking_item_id = @item AND p.cancelled_at IS NULL AND p.id IN ({string.Join(", ", names)})
                AND NOT EXISTS (SELECT 1 FROM passenger_check_ins c WHERE c.passenger_id = p.id)
            """);
        command.Parameters.AddWithValue("@actor", actorId);
        command.Parameters.AddWithValue("@item", itemId);
        for (var i = 0; i < names.Count; i++) command.Parameters.AddWithValue(names[i], passengerIds[i]);
        return await command.ExecuteNonQueryAsync(ct) == passengerIds.Count;
    }

    /// <summary>
    /// Lowers the head counts, the seats and the price lines of a paid tour item; false when the item is no longer
    /// confirmed or the counts would leave no adult.
    /// </summary>
    public async Task<bool> ShrinkTourItemAsync(ulong itemId, int adults, int children, int infants,
        BookingSnapshot snapshot, CancellationToken ct)
    {
        await using var command = Command("""
            UPDATE tour_booking_details td JOIN booking_items i ON i.id = td.booking_item_id
            SET td.adult_count = td.adult_count - @adults, td.child_count = td.child_count - @children,
                td.infant_count = td.infant_count - @infants, i.quantity = i.quantity - @adults - @children,
                i.price_snapshot = @snapshot
            WHERE td.booking_item_id = @item AND i.status = 'confirmed' AND td.adult_count - @adults >= 1
                AND td.child_count >= @children AND td.infant_count >= @infants
            """);
        command.Parameters.AddWithValue("@adults", adults);
        command.Parameters.AddWithValue("@children", children);
        command.Parameters.AddWithValue("@infants", infants);
        command.Parameters.AddWithValue("@snapshot", JsonSerializer.Serialize(snapshot, SnapshotJson));
        command.Parameters.AddWithValue("@item", itemId);
        return await command.ExecuteNonQueryAsync(ct) > 0;
    }

    /// <summary>The order's paid amount and what its pending + succeeded refunds owe; payment row locked.</summary>
    public async Task<(decimal Paid, decimal Owed)> LockPaymentRoomAsync(ulong bookingId, CancellationToken ct)
    {
        await using var command = Command("""
            SELECT p.amount, (SELECT COALESCE(SUM(r.amount), 0) FROM refunds r
                WHERE r.payment_id = p.id AND r.status <> 'failed') AS owed
            FROM payments p WHERE p.booking_id = @booking AND p.status = 'succeeded'
            ORDER BY p.id DESC LIMIT 1 FOR UPDATE
            """);
        command.Parameters.AddWithValue("@booking", bookingId);
        await using var reader = await command.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct))
            throw new InvalidOperationException($"Paid booking {bookingId} has no payment.");
        return (reader.GetDecimal("amount"), reader.GetDecimal("owed"));
    }

    /// <summary>The refund just inserted on this connection, for booking_changes.refund_id.</summary>
    public async Task<ulong> LastInsertIdAsync(CancellationToken ct)
    {
        await using var command = Command("SELECT LAST_INSERT_ID()");
        return Convert.ToUInt64(await command.ExecuteScalarAsync(ct));
    }

    /// <summary>Voids every QR printed so far: the scanner rejects an older version (TicketToken).</summary>
    public async Task BumpTicketVersionAsync(ulong itemId, CancellationToken ct)
    {
        await using var command =
            Command("UPDATE tour_tickets SET version = version + 1 WHERE booking_item_id = @item");
        command.Parameters.AddWithValue("@item", itemId);
        await command.ExecuteNonQueryAsync(ct);
    }

    public async Task InsertBookingChangeAsync(NewBookingChange change, CancellationToken ct)
    {
        await using var command = Command("""
            INSERT INTO booking_changes (booking_id, change_type, seats_delta, amount_delta, fee_amount, refund_id,
                summary, reason, created_by_user_id)
            VALUES (@booking, @type, @seats, @amount, @fee, @refund, @summary, @reason, @actor)
            """);
        command.Parameters.AddWithValue("@booking", change.BookingId);
        command.Parameters.AddWithValue("@type", change.Type);
        command.Parameters.AddWithValue("@seats", change.SeatsDelta);
        command.Parameters.AddWithValue("@amount", change.AmountDelta);
        command.Parameters.AddWithValue("@fee", change.Fee);
        command.Parameters.AddWithValue("@refund", change.RefundId);
        command.Parameters.AddWithValue("@summary", change.Summary);
        command.Parameters.AddWithValue("@reason", change.Reason);
        command.Parameters.AddWithValue("@actor", change.CreatedBy);
        await command.ExecuteNonQueryAsync(ct);
    }
}
