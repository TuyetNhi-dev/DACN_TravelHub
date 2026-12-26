using System.Globalization;
using MySqlConnector;
using TravelHub.Api.Data;
using TravelHub.Api.Features.Admin.Audit;
using TravelHub.Api.Features.Admin.Departures;
using TravelHub.Api.Features.Tours;
using static TravelHub.Api.Tests.LocalTestDatabase;

namespace TravelHub.Api.Tests;

/// <summary>
/// The conditions of the departure screens are repeated in the UPDATE itself (compare-and-set), so a check done in
/// C# a moment earlier cannot be outrun. Borrows one real departure, changes its status or minimum for a moment and
/// puts everything back, audit rows included. Real database, opt-in (see <see cref="LocalTestDatabase"/>).
/// </summary>
[Collection(LocalTestDatabase.Collection)]
public sealed class DepartureGuardDatabaseTests
{
    [DatabaseFact]
    public async Task Guaranteeing_without_a_reason_is_refused_in_sql_while_paid_guests_are_under_the_minimum()
    {
        var connections = Connections();
        await LoadActorAsync(connections);
        var (_, departureId) = await FixturesAsync(connections);
        var id = ulong.Parse(departureId, CultureInfo.InvariantCulture);
        var (status, minGuests) = await StateAsync(connections, id);
        var before = await LastAuditIdAsync(connections);
        var repository = new AdminDepartureRepository(connections);
        try
        {
            await ExecuteAsync(connections, "UPDATE tour_departures SET min_guests = capacity WHERE id = @id", id);

            Assert.False(await repository.SetStatusAsync(id, status, DepartureStatus.Guaranteed, null, Audit(id),
                CancellationToken.None, requireMinimum: true));
            Assert.Equal(status, (await StateAsync(connections, id)).Status);
            // With a reason (requireMinimum off) the same move goes through.
            Assert.True(await repository.SetStatusAsync(id, status, DepartureStatus.Guaranteed, null, Audit(id),
                CancellationToken.None));
        }
        finally
        {
            await RestoreAsync(connections, id, status, minGuests, before);
        }
    }

    [DatabaseFact]
    public async Task A_departure_on_the_road_cannot_be_edited_even_if_the_service_check_was_passed()
    {
        var connections = Connections();
        await LoadActorAsync(connections);
        var (_, departureId) = await FixturesAsync(connections);
        var id = ulong.Parse(departureId, CultureInfo.InvariantCulture);
        var (status, minGuests) = await StateAsync(connections, id);
        var before = await LastAuditIdAsync(connections);
        var repository = new AdminDepartureRepository(connections);
        var row = await repository.FindAsync(id, CancellationToken.None) ?? throw new InvalidOperationException();
        var d = row.Departure;
        var terms = new ValidDepartureTerms(ulong.Parse(d.DepartureLocationId, CultureInfo.InvariantCulture),
            row.BranchId, d.Capacity, d.MinGuests, d.AdultPrice, d.ChildPrice, d.InfantPrice, d.IsNonRefundable);
        try
        {
            await ExecuteAsync(connections, "UPDATE tour_departures SET status = 'in_progress' WHERE id = @id", id);

            Assert.False(await repository.UpdateAsync(id, terms, new MeetingPlan("Nhà hát lớn", null), Audit(id),
                CancellationToken.None));
        }
        finally
        {
            await RestoreAsync(connections, id, status, minGuests, before);
        }
    }

    [DatabaseFact]
    public async Task The_seat_reserving_update_stops_on_the_close_day()
    {
        var connections = Connections();
        var (repository, _, _) = Services(connections);
        var today = Clock.Today;
        // sales_close_days allows 0–30, so borrow a departure leaving within that range.
        var (id, daysLeft, closeDays) = await NearDepartureAsync(connections, today);
        try
        {
            // Close day: departure − today = sales_close_days, so not on sale any more.
            await ExecuteAsync(connections, "UPDATE tour_departures SET sales_close_days = @days WHERE id = @id", id,
                ("@days", daysLeft));
            await using (var session = await repository.BeginWriteAsync(CancellationToken.None))
                Assert.False(await session.TryReserveSeatsAsync(id, 1, today, CancellationToken.None));
            // The day before the close day: still on sale (the transaction is rolled back, no seat is kept).
            await ExecuteAsync(connections, "UPDATE tour_departures SET sales_close_days = @days WHERE id = @id", id,
                ("@days", daysLeft - 1));
            await using (var session = await repository.BeginWriteAsync(CancellationToken.None))
                Assert.True(await session.TryReserveSeatsAsync(id, 1, today, CancellationToken.None));
        }
        finally
        {
            await ExecuteAsync(connections, "UPDATE tour_departures SET sales_close_days = @days WHERE id = @id", id,
                ("@days", closeDays));
        }
    }

    private static async Task<(ulong Id, int DaysLeft, int CloseDays)> NearDepartureAsync(
        MySqlConnectionFactory connections, DateOnly today)
    {
        await using var connection = await connections.OpenAsync(CancellationToken.None);
        await using var command = new MySqlCommand("""
            SELECT d.id, DATEDIFF(d.departure_date, @today), d.sales_close_days FROM tour_departures d
            WHERE d.status = 'open' AND DATEDIFF(d.departure_date, @today) BETWEEN 4 AND 30
                AND d.capacity - d.reserved_seats >= 1
                AND EXISTS (SELECT 1 FROM tours t WHERE t.id = d.tour_id AND t.status = 'published')
            ORDER BY d.departure_date LIMIT 1
            """, connection);
        command.Parameters.AddWithValue("@today", today);
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) throw new InvalidOperationException("Needs an open departure 4–30 days away.");
        return (Convert.ToUInt64(reader.GetValue(0)), reader.GetInt32(1), reader.GetInt32(2));
    }

    // Any real user works as the actor; the seeded ADMIN account is always there (ids change when seeds rerun).
    private static ulong actorId;

    private static AuditEntry Audit(ulong id) => new(actorId, AuditActions.DepartureStatus, AuditEntities.Departure,
        id.ToString(CultureInfo.InvariantCulture), null, null, "Test chặn trong SQL", null);

    private static async Task LoadActorAsync(MySqlConnectionFactory connections)
    {
        await using var connection = await connections.OpenAsync(CancellationToken.None);
        await using var command = new MySqlCommand(
            "SELECT id FROM users WHERE email = 'quantri@saihanh.example'", connection);
        actorId = Convert.ToUInt64(await command.ExecuteScalarAsync()
            ?? throw new InvalidOperationException("Needs the demo seed (quantri@saihanh.example)."));
    }

    private static async Task<(string Status, int MinGuests)> StateAsync(MySqlConnectionFactory connections, ulong id)
    {
        await using var connection = await connections.OpenAsync(CancellationToken.None);
        await using var command = new MySqlCommand(
            "SELECT status, min_guests FROM tour_departures WHERE id = @id", connection);
        command.Parameters.AddWithValue("@id", id);
        await using var reader = await command.ExecuteReaderAsync();
        await reader.ReadAsync();
        return (reader.GetString(0), reader.GetInt32(1));
    }

    private static async Task RestoreAsync(MySqlConnectionFactory connections, ulong id, string status, int minGuests,
        ulong auditBefore)
    {
        await ExecuteAsync(connections, "UPDATE tour_departures SET status = @status, min_guests = @min, "
            + "cancel_reason = NULL, cancelled_at = NULL WHERE id = @id", id, ("@status", status), ("@min", minGuests));
        await ExecuteAsync(connections, "DELETE FROM audit_logs WHERE id > @before AND entity_type = 'departure' "
            + "AND entity_id = @id AND summary = 'Test chặn trong SQL'", id, ("@before", auditBefore));
    }

    private static async Task<ulong> LastAuditIdAsync(MySqlConnectionFactory connections)
    {
        await using var connection = await connections.OpenAsync(CancellationToken.None);
        await using var command = new MySqlCommand("SELECT COALESCE(MAX(id), 0) FROM audit_logs", connection);
        return Convert.ToUInt64(await command.ExecuteScalarAsync());
    }

    private static async Task ExecuteAsync(MySqlConnectionFactory connections, string sql, ulong id,
        params (string Name, object Value)[] parameters)
    {
        await using var connection = await connections.OpenAsync(CancellationToken.None);
        await using var command = new MySqlCommand(sql, connection);
        command.Parameters.AddWithValue("@id", id);
        foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value);
        await command.ExecuteNonQueryAsync();
    }
}
