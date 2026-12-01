using MySqlConnector;
using TravelHub.Api.Data;
using TravelHub.Api.Features.Admin.Audit;
using TravelHub.Api.Features.Bookings;

namespace TravelHub.Api.Features.Admin.Bookings;

public sealed record RefundRow(decimal Amount, string Status);

public sealed record BookingOwnerRow(ulong? SellingBranchId, string Code, string CustomerName, DateTime CreatedAt);

/// <summary>Payments, back-office history and internal notes of one order (migration 016 adds booking_notes).</summary>
public sealed class BookingActivityRepository(MySqlConnectionFactory connections)
{
    public async Task<BookingOwnerRow?> FindAsync(ulong bookingId, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand("""
            SELECT b.selling_branch_id, b.booking_code, u.full_name, b.created_at
            FROM bookings b JOIN users u ON u.id = b.customer_id WHERE b.id = @id
            """, connection);
        command.Parameters.AddWithValue("@id", bookingId);
        return await command.ReadSingleAsync(r => new BookingOwnerRow(
            r.IsDBNull(r.GetOrdinal("selling_branch_id")) ? null : r.GetUInt64("selling_branch_id"),
            r.GetString("booking_code"), r.GetString("full_name"), r.GetUtcDateTime("created_at")), ct);
    }

    public async Task<BookingActivityDto> ReadAsync(BookingOwnerRow owner, ulong bookingId, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        var payments = await ListAsync(connection, """
            SELECT id, provider, amount, status, paid_at, created_at FROM payments
            WHERE booking_id = @id ORDER BY created_at, id
            """, bookingId, r => new BookingPaymentDto(r.GetId("id"), r.GetString("provider"), r.GetDecimal("amount"),
            r.GetString("status"), r.GetNullableUtcDateTime("paid_at"), r.GetUtcDateTime("created_at")), ct);
        var changes = await ListAsync(connection, $"""
            SELECT a.created_at, u.full_name, a.action, a.summary
            FROM audit_logs a JOIN users u ON u.id = a.actor_user_id
            WHERE a.entity_type = '{AuditEntities.Booking}' AND a.entity_id = @id
                AND a.action <> '{AuditActions.BookingNote}'
            """, bookingId, r => new BookingHistoryDto(r.GetUtcDateTime("created_at"), r.GetString("full_name"),
            r.GetString("action"), r.GetString("summary")), ct);
        var notes = await ListAsync(connection, """
            SELECT n.id, u.full_name, n.body, n.created_at
            FROM booking_notes n JOIN users u ON u.id = n.author_user_id
            WHERE n.booking_id = @id ORDER BY n.created_at DESC, n.id DESC
            """, bookingId, r => new BookingNoteDto(r.GetId("id"), r.GetString("full_name"), r.GetString("body"),
            r.GetUtcDateTime("created_at")), ct);
        var refunds = await ListAsync(connection, """
            SELECT r.id, r.amount, r.status, r.reason, r.created_at, r.provider_refund_id
            FROM refunds r JOIN payments p ON p.id = r.payment_id
            WHERE p.booking_id = @id ORDER BY r.created_at, r.id
            """, bookingId, r => new BookingRefundDto(r.GetId("id"), r.GetDecimal("amount"), r.GetString("status"),
            r.GetNullableString("reason"), r.GetUtcDateTime("created_at"), r.GetNullableString("provider_refund_id")),
            ct);
        return new BookingActivityDto(payments,
            BookingNoteRules.History(owner.CreatedAt, owner.CustomerName, changes), notes, refunds);
    }

    /// <summary>Adds the note and its audit row in one transaction (the audit summary never repeats the text).</summary>
    public Task<ulong> AddNoteAsync(ulong bookingId, ulong authorId, string text, AuditEntry audit,
        CancellationToken ct) =>
        connections.InTransactionAsync(async tx =>
        {
            var id = await tx.InsertAsync(
                "INSERT INTO booking_notes (booking_id, author_user_id, body) VALUES (@booking, @author, @body)", ct,
                ("@booking", bookingId), ("@author", authorId), ("@body", text));
            await AuditLogWriter.WriteAsync(tx.Connection, tx.Inner, audit, ct);
            return id;
        }, ct);

    /// <summary>
    /// A refund of this order (refunds hang off the order's payment); null when the id belongs to another order.
    /// </summary>
    public async Task<RefundRow?> FindRefundAsync(ulong bookingId, ulong refundId, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand(RefundOfBooking, connection);
        command.Parameters.AddWithValue("@booking", bookingId);
        command.Parameters.AddWithValue("@refund", refundId);
        return await command.ReadSingleAsync(ReadRefund, ct);
    }

    /// <summary>
    /// Closes a pending refund and writes its audit row in one transaction. The row is locked and re-read, so two
    /// managers clicking at once cannot both close it: the second gets false. A refund code already used by another
    /// refund fails on the unique key (MySqlException 1062) and rolls back.
    /// </summary>
    public Task<bool> ResolveRefundAsync(ulong bookingId, ulong refundId, RefundResolution resolution,
        AuditEntry audit, CancellationToken ct) =>
        connections.InTransactionAsync(async tx =>
        {
            await using var find = tx.Command(RefundOfBooking + " FOR UPDATE", ("@booking", bookingId),
                ("@refund", refundId));
            var refund = await find.ReadSingleAsync(ReadRefund, ct);
            if (refund?.Status != RefundStatus.Pending) return false;
            await tx.ExecuteAsync("UPDATE refunds SET status = @status, provider_refund_id = @code WHERE id = @refund",
                ct, ("@status", resolution.Status), ("@code", resolution.ProviderRefundId), ("@refund", refundId));
            await AuditLogWriter.WriteAsync(tx.Connection, tx.Inner, audit, ct);
            return true;
        }, ct);

    private const string RefundOfBooking = """
        SELECT r.amount, r.status FROM refunds r JOIN payments p ON p.id = r.payment_id
        WHERE r.id = @refund AND p.booking_id = @booking
        """;

    private static RefundRow ReadRefund(MySqlDataReader reader) =>
        new(reader.GetDecimal("amount"), reader.GetString("status"));

    private static async Task<IReadOnlyList<T>> ListAsync<T>(MySqlConnection connection, string sql, ulong bookingId,
        Func<MySqlDataReader, T> read, CancellationToken ct)
    {
        await using var command = new MySqlCommand(sql, connection);
        command.Parameters.AddWithValue("@id", bookingId);
        return await command.ReadAllAsync(read, ct);
    }
}
