using System.Globalization;
using Microsoft.Extensions.Logging.Abstractions;
using MySqlConnector;
using TravelHub.Api.Data;
using TravelHub.Api.Features.Admin.Audit;
using TravelHub.Api.Features.Admin.Departures;
using TravelHub.Api.Features.Bookings;
using static TravelHub.Api.Tests.LocalTestDatabase;
using TravelHub.Api.Features.Tours;

namespace TravelHub.Api.Tests;

/// <summary>
/// Completing a departure completes its confirmed orders in the same transaction, one audit row each, and leaves an
/// order in any other state alone. Borrows one real departure, puts its status back and deletes its orders and audit
/// rows afterwards. Real database, opt-in (see <see cref="LocalTestDatabase"/>).
/// </summary>
[Collection(LocalTestDatabase.Collection)]
public sealed class DepartureCompletionDatabaseTests
{
    [DatabaseFact]
    public async Task Completing_a_departure_completes_only_its_confirmed_orders_with_one_audit_row_each()
    {
        var connections = Connections();
        var (customerId, departureId) = await FixturesAsync(connections);
        var (repository, bookings, _) = Services(connections);
        var completion = new DepartureCompletion(repository, NullLogger<DepartureCompletion>.Instance);
        var originalStatus = await ScalarAsync(connections, "SELECT status FROM tour_departures WHERE id = @id",
            departureId);
        var lastAudit = await ScalarAsync(connections, "SELECT COALESCE(MAX(id), 0) FROM audit_logs", departureId);
        var paid = await BookAsync(bookings, customerId, departureId);
        var held = await BookAsync(bookings, customerId, departureId);
        try
        {
            await ExecuteAsync(connections, "UPDATE booking_items i JOIN bookings b ON b.id = i.booking_id"
                + " SET i.status = 'confirmed', b.status = 'confirmed' WHERE b.id = @id", paid.Id);
            await ExecuteAsync(connections, "UPDATE tour_departures SET status = 'in_progress' WHERE id = @id",
                departureId);

            var done = await completion.CompleteAsync(Id(departureId), DepartureStatus.InProgress,
                Audit(customerId, AuditActions.DepartureStatus, AuditEntities.Departure, departureId),
                item => Task.FromResult(Audit(customerId, AuditActions.BookingComplete, AuditEntities.Booking,
                    ResourceIdText(item.BookingId))), CancellationToken.None);

            Assert.True(done);
            Assert.Equal(DepartureStatus.Completed, await ScalarAsync(connections,
                "SELECT status FROM tour_departures WHERE id = @id", departureId));
            Assert.Equal(BookingItemStatus.Completed, await ItemStatusAsync(connections, paid.Id));
            Assert.Equal(BookingItemStatus.Pending, await ItemStatusAsync(connections, held.Id));
            Assert.Equal("1", await ScalarAsync(connections, "SELECT COUNT(*) FROM audit_logs WHERE id > "
                + lastAudit + " AND action = 'booking.complete' AND entity_id = @id", paid.Id));
            // A second staff member acting on the old status changes nothing.
            Assert.False(await completion.CompleteAsync(Id(departureId), DepartureStatus.InProgress,
                Audit(customerId, AuditActions.DepartureStatus, AuditEntities.Departure, departureId),
                _ => throw new InvalidOperationException("No order may be touched."), CancellationToken.None));
        }
        finally
        {
            await ExecuteAsync(connections, $"DELETE FROM audit_logs WHERE id > {lastAudit}"
                + " AND entity_id IN (@id, @paid, @held)", departureId, ("@paid", paid.Id), ("@held", held.Id));
            await DeleteBookingAsync(connections, paid.Id, departureId, seats: 1);
            await DeleteBookingAsync(connections, held.Id, departureId, seats: 1);
            await ExecuteAsync(connections, "UPDATE tour_departures SET status = @status WHERE id = @id", departureId,
                ("@status", originalStatus));
        }
    }

    private static Task<BookingDetailDto> BookAsync(BookingService bookings, ulong customerId, string departureId) =>
        bookings.CreateTourAsync(customerId, new CreateTourBookingRequest(departureId, 1, 0,
            [new PassengerInput("Khách Thử Hoàn Tất", PassengerType.Adult, null)]), CancellationToken.None);

    private static AuditEntry Audit(ulong actor, string action, string entity, string id) =>
        new(actor, action, entity, id, null, null, "Thử hoàn tất lịch", null);

    private static ulong Id(string id) => ulong.Parse(id, CultureInfo.InvariantCulture);

    private static string ResourceIdText(ulong id) => id.ToString(CultureInfo.InvariantCulture);

    private static Task<string> ItemStatusAsync(MySqlConnectionFactory connections, string bookingId) =>
        ScalarAsync(connections, "SELECT status FROM booking_items WHERE booking_id = @id", bookingId);

    private static async Task<string> ScalarAsync(MySqlConnectionFactory connections, string sql, string id)
    {
        await using var connection = await connections.OpenAsync(CancellationToken.None);
        await using var command = new MySqlCommand(sql, connection);
        command.Parameters.AddWithValue("@id", id);
        return Convert.ToString(await command.ExecuteScalarAsync(), CultureInfo.InvariantCulture)!;
    }

    private static async Task ExecuteAsync(MySqlConnectionFactory connections, string sql, string id,
        params (string Name, object Value)[] extra)
    {
        await using var connection = await connections.OpenAsync(CancellationToken.None);
        await using var command = new MySqlCommand(sql, connection);
        command.Parameters.AddWithValue("@id", id);
        foreach (var (name, value) in extra) command.Parameters.AddWithValue(name, value);
        await command.ExecuteNonQueryAsync();
    }
}
