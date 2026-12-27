namespace TravelHub.Api.Features.Bookings;

/// <summary>The balance of deposit orders (migration 032). Every write is compare-and-set on the locked order.
/// </summary>
public sealed partial class BookingWriteSession
{
    /// <summary>The deposit was paid: the rest is owed by <paramref name="dueAtUtc"/>.</summary>
    public async Task StartBalanceAsync(ulong bookingId, decimal balance, DateTime dueAtUtc, CancellationToken ct)
    {
        await using var command = Command("""
            UPDATE bookings SET balance_due = @balance, balance_due_at = @due, balance_reminder_sent_at = NULL
            WHERE id = @id AND payment_plan = @deposit AND balance_due = 0
            """);
        command.Parameters.AddWithValue("@balance", balance);
        command.Parameters.AddWithValue("@due", dueAtUtc);
        command.Parameters.AddWithValue("@id", bookingId);
        command.Parameters.AddWithValue("@deposit", PaymentPlan.Deposit);
        if (await command.ExecuteNonQueryAsync(ct) != 1)
            throw new InvalidOperationException($"Booking {bookingId} already owes a balance.");
    }

    /// <summary>
    /// A change of the order (balance paid, travellers removed, new date) sets what is still owed; only from the
    /// value read under the lock, so two writers never both apply.
    /// </summary>
    /// <param name="dueAtUtc">A new deadline (date change); its reminder is sent again.</param>
    public async Task<bool> SetBalanceAsync(ulong bookingId, decimal expected, decimal balance, DateTime? dueAtUtc,
        CancellationToken ct)
    {
        await using var command = Command("""
            UPDATE bookings SET balance_due = @balance,
                balance_due_at = IF(@balance = 0, balance_due_at, COALESCE(@due, balance_due_at)),
                balance_reminder_sent_at = IF(@due IS NULL, balance_reminder_sent_at, NULL)
            WHERE id = @id AND balance_due = @expected
            """);
        command.Parameters.AddWithValue("@balance", balance);
        command.Parameters.AddWithValue("@due", dueAtUtc);
        command.Parameters.AddWithValue("@id", bookingId);
        command.Parameters.AddWithValue("@expected", expected);
        return await command.ExecuteNonQueryAsync(ct) == 1;
    }

    /// <summary>The order's value after travellers left or the date moved (deposit orders settle against it).</summary>
    public async Task SetOrderValueAsync(ulong bookingId, decimal value, CancellationToken ct)
    {
        await using var command = Command("UPDATE bookings SET order_value = @value WHERE id = @id");
        command.Parameters.AddWithValue("@value", value);
        command.Parameters.AddWithValue("@id", bookingId);
        await command.ExecuteNonQueryAsync(ct);
    }

    /// <summary>Marks the one balance reminder as sent; false when another sweep sent it first.</summary>
    public async Task<bool> MarkBalanceReminderAsync(ulong bookingId, DateTime nowUtc, CancellationToken ct)
    {
        await using var command = Command("""
            UPDATE bookings SET balance_reminder_sent_at = @now
            WHERE id = @id AND balance_reminder_sent_at IS NULL AND balance_due > 0
            """);
        command.Parameters.AddWithValue("@now", nowUtc);
        command.Parameters.AddWithValue("@id", bookingId);
        return await command.ExecuteNonQueryAsync(ct) == 1;
    }
}
