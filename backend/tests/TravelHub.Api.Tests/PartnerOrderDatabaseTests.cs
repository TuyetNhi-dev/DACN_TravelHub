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
using TravelHub.Api.Features.Payments;
using static TravelHub.Api.Tests.LocalTestDatabase;

namespace TravelHub.Api.Tests;

/// <summary>
/// A hotel order: staff confirm with the partner, which sets a 24-hour payment window; once it has passed, two
/// sweeps racing each other cancel the order exactly once and a late simulated payment is refused. Deletes its own
/// order and audit rows. Real database, opt-in (see <see cref="LocalTestDatabase"/>); needs the demo seed.
/// </summary>
[Collection(LocalTestDatabase.Collection)]
public sealed class PartnerOrderDatabaseTests
{
    private const string AdminEmail = "quantri@saihanh.example";

    [DatabaseFact]
    public async Task Confirming_sets_the_payment_window_and_an_overdue_order_is_cancelled_once()
    {
        var connections = Connections();
        var (customerId, _) = await FixturesAsync(connections);
        var (adminId, roomTypeId, checkIn) = await HotelFixtureAsync(connections);
        var (repository, bookings, emails) = Services(connections);
        var options = Options.Create(new BookingOptions { SimulatedPaymentEnabled = true });
        var staff = new AdminBookingService(repository, new AdminAccessService(new OrganizationRepository(connections)),
            Clock, options, emails, NullLogger<AdminBookingService>.Instance);
        var payments = new BookingPaymentService(repository, bookings, Clock,
            NullLogger<BookingPaymentService>.Instance, new VnPayPaymentGateway(Options.Create(new VnPayOptions())),
            new SePayPaymentGateway(Options.Create(new SePayOptions())),
            new SePayOrderClient(new HttpClient(), Options.Create(new SePayOptions()),
                NullLogger<SePayOrderClient>.Instance), emails, options);
        var booking = await bookings.CreateHotelAsync(customerId, new CreateHotelBookingRequest(roomTypeId, checkIn,
            checkIn.AddDays(2), 1, 2, "Khách Thử Đối Tác"), CancellationToken.None);
        var auditBefore = await LastAuditIdAsync(connections);
        try
        {
            var before = DateTime.UtcNow;
            var confirmed = await staff.ConfirmAsync(Admin(adminId), booking.Id, new ConfirmBookingRequest("HTL-T1"),
                CancellationToken.None);
            Assert.Equal(BookingItemStatus.AwaitingPayment, confirmed.ItemStatus);
            Assert.InRange(confirmed.PaymentDueAt!.Value, before.AddHours(24).AddMinutes(-1),
                DateTime.UtcNow.AddHours(24).AddMinutes(1));

            await ExecuteAsync(connections,
                "UPDATE bookings SET payment_due_at = UTC_TIMESTAMP(6) - INTERVAL 1 MINUTE WHERE id = @id", booking.Id);
            await Task.WhenAll(payments.ExpireHoldsAsync(CancellationToken.None),
                payments.ExpireHoldsAsync(CancellationToken.None));

            Assert.Equal(BookingItemStatus.Cancelled, (await bookings.GetForCustomerAsync(customerId, booking.Id,
                CancellationToken.None)).ItemStatus);
            Assert.Equal(409, (await Assert.ThrowsAsync<ApiException>(() => payments.PayAsync(customerId, booking.Id,
                new PayBookingRequest(null, null), CancellationToken.None))).StatusCode);
        }
        finally
        {
            await ExecuteAsync(connections, "DELETE FROM audit_logs WHERE id > " + auditBefore
                + " AND entity_type = 'booking' AND entity_id = @id", booking.Id);
            await ExecuteAsync(connections, "DELETE d FROM hotel_booking_details d JOIN booking_items i"
                + " ON i.id = d.booking_item_id WHERE i.booking_id = @id", booking.Id);
            await DeleteBookingAsync(connections, booking.Id, "0", seats: 0);
        }
    }

    private static Account Admin(ulong adminId) => new(new AuthUserDto(
        adminId.ToString(CultureInfo.InvariantCulture), "Quản trị", AdminEmail, null,
        [new RoleAssignmentDto(RoleCodes.Admin, RoleScopes.Global, null, null)]), "hash", null, AccountStatus.Active);

    /// <summary>The ADMIN account and a room type with an offer covering two nights from 20 days ahead.</summary>
    private static async Task<(ulong Admin, string RoomType, DateOnly CheckIn)> HotelFixtureAsync(
        MySqlConnectionFactory connections)
    {
        var checkIn = Clock.Today.AddDays(20);
        await using var connection = await connections.OpenAsync(CancellationToken.None);
        await using var command = new MySqlCommand("""
            SELECT (SELECT id FROM users WHERE email = @email),
                (SELECT o.room_type_id FROM hotel_offers o WHERE o.status = 'active' AND o.is_non_refundable = 0
                    AND o.valid_from <= @in AND o.valid_to >= @last ORDER BY o.id LIMIT 1)
            """, connection);
        command.Parameters.AddWithValue("@email", AdminEmail);
        command.Parameters.AddWithValue("@in", checkIn);
        command.Parameters.AddWithValue("@last", checkIn.AddDays(1));
        await using var reader = await command.ExecuteReaderAsync();
        await reader.ReadAsync();
        if (reader.IsDBNull(0) || reader.IsDBNull(1))
            throw new InvalidOperationException("Needs the demo seed and a hotel offer 20–21 days ahead.");
        return (Convert.ToUInt64(reader.GetValue(0)),
            Convert.ToString(reader.GetValue(1), CultureInfo.InvariantCulture)!, checkIn);
    }

    private static async Task<ulong> LastAuditIdAsync(MySqlConnectionFactory connections)
    {
        await using var connection = await connections.OpenAsync(CancellationToken.None);
        await using var command = new MySqlCommand("SELECT COALESCE(MAX(id), 0) FROM audit_logs", connection);
        return Convert.ToUInt64(await command.ExecuteScalarAsync());
    }

    private static async Task ExecuteAsync(MySqlConnectionFactory connections, string sql, string bookingId)
    {
        await using var connection = await connections.OpenAsync(CancellationToken.None);
        await using var command = new MySqlCommand(sql, connection);
        command.Parameters.AddWithValue("@id", bookingId);
        await command.ExecuteNonQueryAsync();
    }
}
