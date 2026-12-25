using MySqlConnector;
using TravelHub.Api.Data;
using TravelHub.Api.Features.Admin.Audit;
using TravelHub.Api.Features.Bookings;

namespace TravelHub.Api.Features.Admin.Bookings;

/// <param name="CreatedBy">Staff who queued it (migration 028); null for the customer or the system.</param>
public sealed record RefundRow(decimal Amount, string Status, ulong? CreatedBy = null, decimal? PolicyAmount = null);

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
            SELECT r.id, r.amount, r.status, r.reason, r.created_at, r.provider_refund_id, r.policy_amount,
                r.created_by_user_id, creator.full_name AS created_by_name, resolver.full_name AS resolved_by_name,
                r.retry_of_refund_id, EXISTS (SELECT 1 FROM refunds x WHERE x.retry_of_refund_id = r.id) AS retried
            FROM refunds r JOIN payments p ON p.id = r.payment_id
            LEFT JOIN users creator ON creator.id = r.created_by_user_id
            LEFT JOIN users resolver ON resolver.id = r.resolved_by_user_id
            WHERE p.booking_id = @id ORDER BY r.created_at, r.id
            """, bookingId, ReadRefundLine, ct);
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
    /// <remarks>
    /// The UPDATE repeats the second-person rule (RefundApprovalRules): a waived refund cannot be marked refunded
    /// by its creator even if the service check was raced.
    /// </remarks>
    public Task<bool> ResolveRefundAsync(ulong bookingId, ulong refundId, RefundResolution resolution, ulong actorId,
        AuditEntry audit, CancellationToken ct) =>
        connections.InTransactionAsync(async tx =>
        {
            await using var find = tx.Command(RefundOfBooking + " FOR UPDATE", ("@booking", bookingId),
                ("@refund", refundId));
            var refund = await find.ReadSingleAsync(ReadRefund, ct);
            if (refund?.Status != RefundStatus.Pending) return false;
            var rows = await tx.ExecuteAsync("""
                UPDATE refunds SET status = @status, provider_refund_id = @code, resolved_by_user_id = @actor,
                    resolved_at = UTC_TIMESTAMP(6)
                WHERE id = @refund AND status = 'pending'
                    AND NOT (@status = 'succeeded' AND created_by_user_id <=> @actor
                        AND (policy_amount IS NULL OR amount > policy_amount))
                """, ct, ("@status", resolution.Status), ("@code", resolution.ProviderRefundId),
                ("@actor", actorId), ("@refund", refundId));
            if (rows == 0) return false;
            await AuditLogWriter.WriteAsync(tx.Connection, tx.Inner, audit, ct);
            return true;
        }, ct);

    /// <summary>
    /// Creates a failed refund again: a new pending refund of the same amount, linked to the old one, with the
    /// audit row, in one transaction. The payment row is locked while its refunds are summed, so the refunds of one
    /// payment never pass what it collected; the UNIQUE key on retry_of_refund_id stops a second retry (1062).
    /// </summary>
    /// <returns>False when the refund is not failed (any more).</returns>
    public Task<bool> RetryRefundAsync(ulong bookingId, ulong refundId, ulong actorId, AuditEntry audit,
        CancellationToken ct) =>
        connections.InTransactionAsync(async tx =>
        {
            await using var find = tx.Command(RefundOfBooking + " FOR UPDATE", ("@booking", bookingId),
                ("@refund", refundId));
            var old = await find.ReadSingleAsync(r => new RefundSource(ReadRefund(r), r.GetUInt64("payment_id"),
                NullableId(r, "booking_item_id"), r.GetNullableString("reason")), ct);
            if (old?.Row is not { Status: RefundStatus.Failed } row) return false;
            await using var money = tx.Command("""
                SELECT p.amount, (SELECT COALESCE(SUM(r.amount), 0) FROM refunds r
                    WHERE r.payment_id = p.id AND r.status <> 'failed') AS owed
                FROM payments p WHERE p.id = @payment FOR UPDATE
                """, ("@payment", old.PaymentId));
            var payment = await money.ReadSingleAsync(r => new PaymentMoney(r.GetDecimal("amount"),
                r.GetDecimal("owed")), ct) ?? throw new InvalidOperationException("Refund without its payment.");
            RefundApprovalRules.EnsureWithinPayment(payment.Paid, payment.Owed, row.Amount);
            await tx.ExecuteAsync("""
                INSERT INTO refunds (payment_id, booking_item_id, amount, reason, status, policy_amount,
                    created_by_user_id, retry_of_refund_id)
                VALUES (@payment, @item, @amount, @reason, 'pending', @policy, @actor, @old)
                """, ct, ("@payment", old.PaymentId), ("@item", old.ItemId), ("@amount", row.Amount),
                ("@reason", RefundRetryReason(refundId, old.Reason)), ("@policy", row.PolicyAmount),
                ("@actor", actorId), ("@old", refundId));
            await AuditLogWriter.WriteAsync(tx.Connection, tx.Inner, audit, ct);
            return true;
        }, ct);

    private sealed record RefundSource(RefundRow Row, ulong PaymentId, ulong? ItemId, string? Reason);

    private sealed record PaymentMoney(decimal Paid, decimal Owed);

    /// <summary>refunds.reason is VARCHAR(500): the old reason is cut to fit after the prefix.</summary>
    private static string RefundRetryReason(ulong oldId, string? oldReason)
    {
        var text = $"Tạo lại từ khoản hoàn #{oldId}" + (oldReason is null ? "" : $": {oldReason}");
        return text.Length <= RefundResolutionRules.MaxReasonLength ? text
            : text[..RefundResolutionRules.MaxReasonLength];
    }

    private const string RefundOfBooking = """
        SELECT r.amount, r.status, r.created_by_user_id, r.policy_amount, r.payment_id, r.booking_item_id, r.reason
        FROM refunds r JOIN payments p ON p.id = r.payment_id
        WHERE r.id = @refund AND p.booking_id = @booking
        """;

    private static RefundRow ReadRefund(MySqlDataReader reader) =>
        new(reader.GetDecimal("amount"), reader.GetString("status"), NullableId(reader, "created_by_user_id"),
            reader.GetNullableDecimal("policy_amount"));

    private static ulong? NullableId(MySqlDataReader reader, string column) =>
        reader.IsDBNull(reader.GetOrdinal(column)) ? null : reader.GetUInt64(column);

    private static BookingRefundDto ReadRefundLine(MySqlDataReader r)
    {
        var status = r.GetString("status");
        var amount = r.GetDecimal("amount");
        return new BookingRefundDto(r.GetId("id"), amount, status, r.GetNullableString("reason"),
            r.GetUtcDateTime("created_at"), r.GetNullableString("provider_refund_id"),
            r.GetNullableString("created_by_name"), r.GetNullableString("resolved_by_name"),
            NullableId(r, "retry_of_refund_id")?.ToString(System.Globalization.CultureInfo.InvariantCulture),
            RefundApprovalRules.NeedsSecondPerson(amount, r.GetNullableDecimal("policy_amount"),
                NullableId(r, "created_by_user_id")),
            status == RefundStatus.Failed && !r.GetBoolean("retried"));
    }

    private static async Task<IReadOnlyList<T>> ListAsync<T>(MySqlConnection connection, string sql, ulong bookingId,
        Func<MySqlDataReader, T> read, CancellationToken ct)
    {
        await using var command = new MySqlCommand(sql, connection);
        command.Parameters.AddWithValue("@id", bookingId);
        return await command.ReadAllAsync(read, ct);
    }
}
