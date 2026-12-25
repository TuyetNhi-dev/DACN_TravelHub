using System.Collections.Concurrent;
using System.Globalization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MySqlConnector;
using TravelHub.Api.Common.Email;
using TravelHub.Api.Configuration;
using TravelHub.Api.Data;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Admin.Departures;
using TravelHub.Api.Features.Auth;
using TravelHub.Api.Features.Bookings;
using static TravelHub.Api.Tests.LocalTestDatabase;

namespace TravelHub.Api.Tests;

/// <summary>
/// Moving the meeting point of a departure with paid orders emails each of them once, after the edit is saved;
/// saving the same point again sends nothing. Puts the meeting point back and deletes its audit rows. Real
/// database, opt-in (see <see cref="LocalTestDatabase"/>); needs the demo seed (paid tour orders, ADMIN account).
/// </summary>
[Collection(LocalTestDatabase.Collection)]
public sealed partial class MeetingChangeDatabaseTests
{
    private const string AdminEmail = "quantri@saihanh.example";

    [DatabaseFact]
    public async Task A_new_meeting_point_emails_every_paid_order_once()
    {
        var connections = Connections();
        var (adminId, departureId, paidOrders) = await FixtureAsync(connections);
        var sender = new CountingSender();
        var repository = new BookingRepository(connections);
        var emails = new BookingEmailNotifier(repository, sender, Options.Create(new EmailOptions()),
            NullLogger<BookingEmailNotifier>.Instance);
        var departures = new AdminDepartureRepository(connections);
        var service = new AdminDepartureService(new AdminAccessService(new OrganizationRepository(connections)),
            departures, new DepartureCancellation(repository, emails, NullLogger<DepartureCancellation>.Instance),
            new DepartureCompletion(repository, NullLogger<DepartureCompletion>.Instance), Clock, emails);
        var current = (await departures.FindAsync(departureId, CancellationToken.None))!.Departure;
        var auditBefore = await LastAuditIdAsync(connections);
        try
        {
            await service.UpdateAsync(Admin(adminId), current.Id, Request(current, "Điểm tập trung thử nghiệm"),
                CancellationToken.None);
            Assert.Equal(paidOrders, sender.Owners);

            await service.UpdateAsync(Admin(adminId), current.Id, Request(current, "Điểm tập trung thử nghiệm"),
                CancellationToken.None);
            Assert.Equal(paidOrders, sender.Owners);
        }
        finally
        {
            await ExecuteAsync(connections, "UPDATE tour_departures SET meeting_point = @point, meeting_time = @time "
                + "WHERE id = @id", ("@point", current.MeetingPoint), ("@time", current.MeetingTime),
                ("@id", departureId));
            await ExecuteAsync(connections, "DELETE FROM audit_logs WHERE id > @before AND entity_type = 'departure' "
                + "AND entity_id = @id", ("@before", auditBefore), ("@id", departureId));
        }
    }

    private static UpdateDepartureRequest Request(AdminDepartureDto d, string point) => new(d.BranchId, d.Capacity,
        d.MinGuests, d.AdultPrice, d.ChildPrice, d.InfantPrice, d.IsNonRefundable, point, d.MeetingTime,
        d.SalesCloseDays);

    private static Account Admin(ulong adminId) => new(new AuthUserDto(
        adminId.ToString(CultureInfo.InvariantCulture), "Quản trị", AdminEmail, null,
        [new RoleAssignmentDto(RoleCodes.Admin, RoleScopes.Global, null, null)]), "hash", null, AccountStatus.Active);

    /// <summary>An editable future departure with at least one paid order, and how many paid orders it has.</summary>
    private static async Task<(ulong Admin, ulong Departure, int PaidOrders)> FixtureAsync(
        MySqlConnectionFactory connections)
    {
        await using var connection = await connections.OpenAsync(CancellationToken.None);
        await using var command = new MySqlCommand("""
            SELECT (SELECT id FROM users WHERE email = @email), d.id, COUNT(*) FROM tour_departures d
            JOIN tour_booking_details td ON td.tour_departure_id = d.id
            JOIN booking_items i ON i.id = td.booking_item_id AND i.status = 'confirmed'
            WHERE d.status IN ('open', 'closed', 'guaranteed') AND d.departure_date > @today
            GROUP BY d.id ORDER BY d.departure_date, d.id LIMIT 1
            """, connection);
        command.Parameters.AddWithValue("@email", AdminEmail);
        command.Parameters.AddWithValue("@today", Clock.Today);
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync() || reader.IsDBNull(0))
            throw new InvalidOperationException("Needs the demo seed: a future departure with a paid order.");
        return (Convert.ToUInt64(reader.GetValue(0)), Convert.ToUInt64(reader.GetValue(1)), reader.GetInt32(2));
    }

    private static async Task<ulong> LastAuditIdAsync(MySqlConnectionFactory connections)
    {
        await using var connection = await connections.OpenAsync(CancellationToken.None);
        await using var command = new MySqlCommand("SELECT COALESCE(MAX(id), 0) FROM audit_logs", connection);
        return Convert.ToUInt64(await command.ExecuteScalarAsync());
    }

    private static async Task ExecuteAsync(MySqlConnectionFactory connections, string sql,
        params (string Name, object? Value)[] parameters)
    {
        await using var connection = await connections.OpenAsync(CancellationToken.None);
        await using var command = new MySqlCommand(sql, connection);
        foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value);
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>Orders that got a meeting-change email (an order booked for someone else sends two).</summary>
    private sealed partial class CountingSender : IEmailSender
    {
        private readonly ConcurrentBag<EmailMessage> sent = [];

        public int Owners => sent.Where(m => m.TextBody.Contains("Điểm tập trung mới"))
            .Select(m => OrderCode().Match(m.TextBody).Groups[1].Value).Distinct().Count();

        [System.Text.RegularExpressions.GeneratedRegex(@"Mã đơn: (\S+)")]
        private static partial System.Text.RegularExpressions.Regex OrderCode();

        public Task<bool> SendAsync(EmailMessage message, CancellationToken ct)
        {
            sent.Add(message);
            return Task.FromResult(true);
        }
    }
}
