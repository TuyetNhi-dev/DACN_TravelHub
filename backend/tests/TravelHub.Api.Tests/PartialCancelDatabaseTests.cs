using System.Globalization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MySqlConnector;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Configuration;
using TravelHub.Api.Data;
using TravelHub.Api.Features.Admin;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Admin.Bookings;
using TravelHub.Api.Features.Auth;
using TravelHub.Api.Features.Bookings;
using TravelHub.Api.Features.Tickets;
using static TravelHub.Api.Tests.LocalTestDatabase;

namespace TravelHub.Api.Tests;

/// <summary>
/// "Hủy bớt khách" on a real paid tour order: one child removed gives back one seat, queues one refund at the fee
/// table, raises the ticket version and leaves one change row; a checked-in traveller is refused; two staff removing
/// the same traveller at once make one change. Deletes its order, changes, refunds and audit rows. Real database,
/// opt-in (see <see cref="LocalTestDatabase"/>); needs the demo seed (ADMIN account).
/// </summary>
[Collection(LocalTestDatabase.Collection)]
public sealed class PartialCancelDatabaseTests
{
    [DatabaseFact]
    public async Task Removing_travellers_moves_seats_money_and_ticket_once()
    {
        var connections = Connections();
        var (customerId, departureId) = await FixturesAsync(connections);
        var adminId = await ScalarAsync(connections, "SELECT id FROM users WHERE email = 'quantri@saihanh.example'");
        var (repository, bookings, emails) = Services(connections);
        var options = Options.Create(new BookingOptions());
        var access = new AdminAccessService(new OrganizationRepository(connections));
        var staff = new AdminBookingService(repository, access, Clock, options, emails,
            NullLogger<AdminBookingService>.Instance);
        var service = new PartialCancellationService(access, repository, staff, Clock, options, emails,
            NullLogger<PartialCancellationService>.Instance);
        var seatsBefore = await ScalarAsync(connections,
            $"SELECT reserved_seats FROM tour_departures WHERE id = {departureId}");
        var booking = await bookings.CreateTourAsync(customerId, new CreateTourBookingRequest(departureId, 2, 1, [
            new PassengerInput("Người Lớn Một", PassengerType.Adult, null),
            new PassengerInput("Người Lớn Hai", PassengerType.Adult, null),
            new PassengerInput("Bé Thử Hủy", PassengerType.Child, null)]), CancellationToken.None);
        var auditBefore = await ScalarAsync(connections, "SELECT COALESCE(MAX(id), 0) FROM audit_logs");
        try
        {
            await ExecuteAsync(connections, $"""
                INSERT INTO payments (booking_id, provider, amount, status, paid_at)
                VALUES (@id, 'vnpay', {booking.Total.ToString(CultureInfo.InvariantCulture)}, 'succeeded',
                    UTC_TIMESTAMP(6));
                UPDATE booking_items SET status = 'confirmed' WHERE booking_id = @id;
                """, booking.Id);
            var itemId = await ScalarAsync(connections,
                $"SELECT id FROM booking_items WHERE booking_id = {booking.Id}");
            await new TicketRepository(connections).EnsureTicketAsync(itemId, CancellationToken.None);
            var detail = await staff.GetAsync(Admin(adminId), booking.Id, CancellationToken.None);
            var child = detail.Passengers.Single(p => p.PassengerType == PassengerType.Child).Id!;
            var secondAdult = detail.Passengers.Last(p => p.PassengerType == PassengerType.Adult).Id!;

            var quote = await service.QuoteAsync(Admin(adminId), booking.Id, child, CancellationToken.None);
            var after = await service.CancelAsync(Admin(adminId), booking.Id,
                new PartialCancelRequest([child], quote.PolicyRefund, quote.PolicyRefund, "Bé ốm không đi được"),
                CancellationToken.None);

            Assert.Equal(1, quote.Seats);
            Assert.Equal(2, after.Passengers.Count);
            Assert.Single(after.Changes!);
            Assert.Equal(seatsBefore + 2, await ScalarAsync(connections,
                $"SELECT reserved_seats FROM tour_departures WHERE id = {departureId}"));
            Assert.Equal(2UL, await ScalarAsync(connections,
                $"SELECT version FROM tour_tickets WHERE booking_item_id = {itemId}"));
            Assert.Equal(1UL, await ScalarAsync(connections, "SELECT COUNT(*) FROM refunds r JOIN payments p"
                + $" ON p.id = r.payment_id WHERE p.booking_id = {booking.Id}"));

            await ExecuteAsync(connections, $"INSERT INTO passenger_check_ins (passenger_id, booking_item_id,"
                + $" checked_in_by) VALUES ({secondAdult}, {itemId}, {adminId})", booking.Id);
            var adultQuote = new PartialCancelRequest([secondAdult], 0, 0, "Khách đổi kế hoạch");
            Assert.Equal(409, (await Assert.ThrowsAsync<ApiException>(() => service.CancelAsync(Admin(adminId),
                booking.Id, adultQuote, CancellationToken.None))).StatusCode);
            await ExecuteAsync(connections, $"DELETE FROM passenger_check_ins WHERE passenger_id = {secondAdult}",
                booking.Id);

            var policy = (await service.QuoteAsync(Admin(adminId), booking.Id, secondAdult, CancellationToken.None))
                .PolicyRefund;
            var request = new PartialCancelRequest([secondAdult], policy, policy, "Khách đổi kế hoạch");
            var results = await Task.WhenAll(Attempt(), Attempt());
            Assert.Equal(1, results.Count(ok => ok));
            Assert.Equal(seatsBefore + 1, await ScalarAsync(connections,
                $"SELECT reserved_seats FROM tour_departures WHERE id = {departureId}"));

            async Task<bool> Attempt()
            {
                try
                {
                    await service.CancelAsync(Admin(adminId), booking.Id, request, CancellationToken.None);
                    return true;
                }
                catch (ApiException) { return false; }
            }
        }
        finally
        {
            await ExecuteAsync(connections, "DELETE FROM audit_logs WHERE id > " + auditBefore
                + " AND entity_type = 'booking' AND entity_id = @id", booking.Id);
            await ExecuteAsync(connections, "DELETE FROM booking_changes WHERE booking_id = @id", booking.Id);
            var left = await ScalarAsync(connections, "SELECT td.adult_count + td.child_count FROM tour_booking_details"
                + $" td JOIN booking_items i ON i.id = td.booking_item_id WHERE i.booking_id = {booking.Id}");
            await DeleteBookingAsync(connections, booking.Id, departureId, seats: (int)left);
        }
    }

    private static Account Admin(ulong id) => new(new AuthUserDto(id.ToString(CultureInfo.InvariantCulture),
        "Quản trị", "quantri@saihanh.example", null,
        [new RoleAssignmentDto(RoleCodes.Admin, RoleScopes.Global, null, null)]), "hash", null, AccountStatus.Active);

    private static async Task<ulong> ScalarAsync(MySqlConnectionFactory connections, string sql)
    {
        await using var connection = await connections.OpenAsync(CancellationToken.None);
        await using var command = new MySqlCommand(sql, connection);
        return Convert.ToUInt64(await command.ExecuteScalarAsync()
            ?? throw new InvalidOperationException("Needs the demo seed."));
    }

    private static async Task ExecuteAsync(MySqlConnectionFactory connections, string sql, string bookingId)
    {
        await using var connection = await connections.OpenAsync(CancellationToken.None);
        await using var command = new MySqlCommand(sql, connection);
        command.Parameters.AddWithValue("@id", bookingId);
        await command.ExecuteNonQueryAsync();
    }
}
