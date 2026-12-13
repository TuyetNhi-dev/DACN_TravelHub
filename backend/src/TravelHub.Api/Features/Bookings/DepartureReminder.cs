using Microsoft.Extensions.Options;
using MySqlConnector;
using TravelHub.Api.Common.Time;
using TravelHub.Api.Configuration;
using TravelHub.Api.Data;
using TravelHub.Api.Features.Admin.Audit;

namespace TravelHub.Api.Features.Bookings;

/// <summary>What the reminder email says about the trip itself (migration 025 adds the meeting fields).</summary>
public sealed record ReminderTrip(DateOnly DepartureDate, string DepartureFrom, string? MeetingPoint,
    TimeOnly? MeetingTime)
{
    public const string MeetingFallback = "Nhân viên sẽ liên hệ báo điểm đón";
}

/// <summary>A confirmed tour item still waiting for its reminder.</summary>
public sealed record DueReminder(ulong ItemId, ulong BookingId);

public static class DepartureReminderRules
{
    /// <summary>
    /// Departures from tomorrow to today + <paramref name="daysBefore"/> (Vietnam calendar). A range rather than a
    /// single day, so an order is still reminded if the server was down when its day came.
    /// </summary>
    public static (DateOnly From, DateOnly To) DueDates(DateOnly today, int daysBefore) =>
        (today.AddDays(1), today.AddDays(Math.Max(1, daysBefore)));

    /// <summary>
    /// DATETIME(6) keeps microseconds: the claim time is cut to that, so releasing it matches exactly.
    /// </summary>
    public static DateTime ClaimTime(DateTime utcNow) =>
        new(utcNow.Ticks - utcNow.Ticks % TimeSpan.TicksPerMicrosecond, DateTimeKind.Utc);
}

public sealed class DepartureReminderRepository(MySqlConnectionFactory connections)
{
    public const int MaxPerSweep = 200;

    public async Task<IReadOnlyList<DueReminder>> ListDueAsync(DateOnly from, DateOnly to, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand("""
            SELECT i.id AS item_id, i.booking_id
            FROM booking_items i
            JOIN tour_booking_details td ON td.booking_item_id = i.id
            JOIN tour_departures d ON d.id = td.tour_departure_id
            WHERE i.status = @confirmed AND i.reminder_sent_at IS NULL AND i.service_type = @tour
                AND d.status NOT IN ('cancelled', 'completed') AND d.departure_date BETWEEN @from AND @to
            ORDER BY d.departure_date, i.id LIMIT @limit
            """, connection);
        command.Parameters.AddWithValue("@confirmed", BookingItemStatus.Confirmed);
        command.Parameters.AddWithValue("@tour", ServiceType.Tour);
        command.Parameters.AddWithValue("@from", from);
        command.Parameters.AddWithValue("@to", to);
        command.Parameters.AddWithValue("@limit", MaxPerSweep);
        return await command.ReadAllAsync(r => new DueReminder(r.GetUInt64("item_id"), r.GetUInt64("booking_id")), ct);
    }

    /// <summary>
    /// Takes the reminder before sending it: only one sweep (or API instance) can move the item from NULL, so the
    /// email goes out at most once. False when someone else already took it or the order is no longer confirmed.
    /// </summary>
    public async Task<bool> ClaimAsync(ulong itemId, DateTime at, CancellationToken ct) =>
        await ExecuteAsync("""
            UPDATE booking_items SET reminder_sent_at = @at
            WHERE id = @id AND reminder_sent_at IS NULL AND status = @confirmed
            """, ct, ("@at", at), ("@id", itemId), ("@confirmed", BookingItemStatus.Confirmed)) == 1;

    /// <summary>Sending failed: gives the item back to the next sweep (only if it still holds our claim).</summary>
    public Task ReleaseAsync(ulong itemId, DateTime claimedAt, CancellationToken ct) =>
        ExecuteAsync("UPDATE booking_items SET reminder_sent_at = NULL WHERE id = @id AND reminder_sent_at = @at",
            ct, ("@id", itemId), ("@at", claimedAt));

    public async Task<ReminderTrip?> FindTripAsync(ulong bookingId, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand("""
            SELECT d.departure_date, l.name AS departure_from, d.meeting_point, d.meeting_time
            FROM booking_items i
            JOIN tour_booking_details td ON td.booking_item_id = i.id
            JOIN tour_departures d ON d.id = td.tour_departure_id
            JOIN locations l ON l.id = d.departure_location_id
            WHERE i.booking_id = @id
            LIMIT 1
            """, connection);
        command.Parameters.AddWithValue("@id", bookingId);
        var rows = await command.ReadAllAsync(r =>
        {
            var time = r.GetOrdinal("meeting_time");
            return new ReminderTrip(r.GetDateOnly("departure_date"), r.GetString("departure_from"),
                r.GetNullableString("meeting_point"),
                r.IsDBNull(time) ? null : TimeOnly.FromTimeSpan(r.GetTimeSpan(time)));
        }, ct);
        return rows.FirstOrDefault();
    }

    /// <summary>The test send changes no data, so its audit row is written on its own.</summary>
    public Task WriteAuditAsync(AuditEntry audit, CancellationToken ct) =>
        connections.InTransactionAsync(async tx =>
        {
            await AuditLogWriter.WriteAsync(tx.Connection, tx.Inner, audit, ct);
            return true;
        }, ct);

    private async Task<int> ExecuteAsync(string sql, CancellationToken ct, params (string Name, object Value)[] values)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand(sql, connection);
        foreach (var (name, value) in values) command.Parameters.AddWithValue(name, value);
        return await command.ExecuteNonQueryAsync(ct);
    }
}

/// <summary>
/// Reminds confirmed tour orders a few days before departure, exactly once: claim (conditional UPDATE), send, and
/// release the claim when the account holder's email failed so the next sweep tries again. A failed email to the
/// đặt hộ contact is only logged: the holder already has it, and resending would duplicate theirs.
/// </summary>
public sealed class DepartureReminderService(DepartureReminderRepository repository, BookingEmailNotifier emails,
    VietnamClock clock, IOptions<BookingOptions> options, ILogger<DepartureReminderService> logger)
{
    public async Task<int> RunAsync(CancellationToken ct)
    {
        var (from, to) = DepartureReminderRules.DueDates(clock.Today, options.Value.ReminderDays);
        var sent = 0;
        foreach (var due in await repository.ListDueAsync(from, to, ct))
        {
            var claimedAt = DepartureReminderRules.ClaimTime(clock.UtcNow);
            if (!await repository.ClaimAsync(due.ItemId, claimedAt, ct)) continue;
            var trip = await repository.FindTripAsync(due.BookingId, ct);
            if (trip is not null && await emails.SendDepartureReminderAsync(due.BookingId, trip, ct))
            {
                sent++;
                continue;
            }
            await repository.ReleaseAsync(due.ItemId, claimedAt, ct);
            logger.LogWarning("Departure reminder for booking {BookingId} not sent; retrying next sweep",
                due.BookingId);
        }
        return sent;
    }
}

/// <summary>
/// Runs the reminder sweep at start-up and then every Booking:ReminderSweepMinutes (default hourly), only when
/// Booking:ReminderEnabled is true; otherwise it stops at once without touching the database.
/// </summary>
public sealed class DepartureReminderJob(IServiceScopeFactory scopes, IOptions<BookingOptions> options,
    ILogger<DepartureReminderJob> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.ReminderEnabled)
        {
            logger.LogInformation("Departure reminders are off (Booking:ReminderEnabled is false)");
            return;
        }
        using var timer = new PeriodicTimer(options.Value.ReminderSweep);
        do
        {
            await SweepAsync(stoppingToken);
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task SweepAsync(CancellationToken ct)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var sent = await scope.ServiceProvider.GetRequiredService<DepartureReminderService>().RunAsync(ct);
            if (sent > 0) logger.LogInformation("Sent {Count} departure reminders", sent);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Shutting down.
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Departure reminder sweep failed; retrying on the next tick");
        }
    }
}
