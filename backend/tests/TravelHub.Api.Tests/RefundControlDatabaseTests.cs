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
using static TravelHub.Api.Tests.LocalTestDatabase;

namespace TravelHub.Api.Tests;

/// <summary>
/// A paid tour cancelled by staff with a full refund (above the fee table): its creator cannot mark it refunded,
/// another manager can mark it failed or refunded; a failed refund is created again once, linked to the old one,
/// and never past what the payment collected. Deletes its order, refunds and audit rows. Real database, opt-in
/// (see <see cref="LocalTestDatabase"/>); needs the demo seed (ADMIN and branch manager accounts).
/// </summary>
[Collection(LocalTestDatabase.Collection)]
public sealed class RefundControlDatabaseTests
{
    [DatabaseFact]
    public async Task Waived_refunds_need_a_second_person_and_failed_ones_are_retried_within_the_payment()
    {
        var connections = Connections();
        var (customerId, departureId) = await FixturesAsync(connections);
        var creatorId = await UserIdAsync(connections, "quantri@saihanh.example");
        var secondId = await UserIdAsync(connections, "quanly.hn@saihanh.example");
        var (repository, bookings, emails) = Services(connections);
        var access = new AdminAccessService(new OrganizationRepository(connections));
        var staff = new AdminBookingService(repository, access, Clock, Options.Create(new BookingOptions()), emails,
            NullLogger<AdminBookingService>.Instance);
        var cancel = new PaidCancellationService(access, repository, staff, Clock,
            Options.Create(new BookingOptions()), emails, NullLogger<PaidCancellationService>.Instance);
        var activity = new BookingActivityService(access, new BookingActivityRepository(connections), emails);
        var booking = await bookings.CreateTourAsync(customerId, new CreateTourBookingRequest(departureId, 1, 0,
            [new PassengerInput("Khách Thử Hoàn Tiền", PassengerType.Adult, null)]), CancellationToken.None);
        var auditBefore = await ScalarAsync(connections, "SELECT COALESCE(MAX(id), 0) FROM audit_logs", null);
        try
        {
            await PayByGatewayAsync(connections, booking.Id, booking.Total);
            await cancel.CancelAsync(Admin(creatorId), booking.Id, new PaidCancelRequest(booking.Total,
                "Miễn phí hủy cho khách thân thiết"), CancellationToken.None);
            var refund = Assert.Single((await activity.GetAsync(Admin(creatorId), booking.Id,
                CancellationToken.None)).Refunds);
            Assert.True(refund.NeedsSecondApprover);

            var refused = await Assert.ThrowsAsync<ApiException>(() => activity.ResolveRefundAsync(Admin(creatorId),
                booking.Id, refund.Id, new ResolveRefundRequest("succeeded", "VNP-T1", null), CancellationToken.None));
            Assert.Equal(403, refused.StatusCode);

            await activity.ResolveRefundAsync(Admin(secondId), booking.Id, refund.Id,
                new ResolveRefundRequest("failed", null, "Cổng VNPAY từ chối"), CancellationToken.None);
            var afterRetry = await activity.RetryRefundAsync(Admin(creatorId), booking.Id, refund.Id,
                CancellationToken.None);
            var retry = Assert.Single(afterRetry.Refunds, r => r.RetryOfId == refund.Id);
            Assert.Equal(("pending", booking.Total), (retry.Status, retry.Amount));
            Assert.Equal(409, (await Assert.ThrowsAsync<ApiException>(() => activity.RetryRefundAsync(
                Admin(creatorId), booking.Id, refund.Id, CancellationToken.None))).StatusCode);

            // Another refund of the same payment leaves no room: retrying the failed retry would pass the payment.
            await activity.ResolveRefundAsync(Admin(secondId), booking.Id, retry.Id,
                new ResolveRefundRequest("failed", null, "Lại bị từ chối"), CancellationToken.None);
            await ExecuteAsync(connections, """
                INSERT INTO refunds (payment_id, booking_item_id, amount, reason, status)
                SELECT p.id, i.id, 1, 'Test vượt số đã thu', 'succeeded' FROM payments p
                JOIN booking_items i ON i.booking_id = p.booking_id WHERE p.booking_id = @id LIMIT 1
                """, booking.Id);
            Assert.Equal(409, (await Assert.ThrowsAsync<ApiException>(() => activity.RetryRefundAsync(
                Admin(creatorId), booking.Id, retry.Id, CancellationToken.None))).StatusCode);
        }
        finally
        {
            await ExecuteAsync(connections, "DELETE FROM audit_logs WHERE id > " + auditBefore
                + " AND entity_type = 'booking' AND entity_id = @id", booking.Id);
            await ExecuteAsync(connections, "UPDATE refunds r JOIN payments p ON p.id = r.payment_id"
                + " SET r.retry_of_refund_id = NULL WHERE p.booking_id = @id", booking.Id);
            await DeleteBookingAsync(connections, booking.Id, departureId, seats: 0);
        }
    }

    /// <summary>Any manager role works here; the separation rule compares people, not roles.</summary>
    private static Account Admin(ulong userId) => new(new AuthUserDto(
        userId.ToString(CultureInfo.InvariantCulture), "Nhân viên thử", "staff@saihanh.example", null,
        [new RoleAssignmentDto(RoleCodes.Admin, RoleScopes.Global, null, null)]), "hash", null, AccountStatus.Active);

    /// <summary>A VNPAY payment, so the refund stays pending for staff (simulated ones succeed at once).</summary>
    private static async Task PayByGatewayAsync(MySqlConnectionFactory connections, string bookingId, decimal total)
    {
        await ExecuteAsync(connections, $"""
            INSERT INTO payments (booking_id, provider, amount, status, paid_at)
            VALUES (@id, 'vnpay', {total.ToString(CultureInfo.InvariantCulture)}, 'succeeded', UTC_TIMESTAMP(6));
            UPDATE booking_items SET status = 'confirmed' WHERE booking_id = @id;
            """, bookingId);
    }

    private static async Task<ulong> UserIdAsync(MySqlConnectionFactory connections, string email) =>
        await ScalarAsync(connections, "SELECT id FROM users WHERE email = @id", email);

    private static async Task<ulong> ScalarAsync(MySqlConnectionFactory connections, string sql, string? id)
    {
        await using var connection = await connections.OpenAsync(CancellationToken.None);
        await using var command = new MySqlCommand(sql, connection);
        if (id is not null) command.Parameters.AddWithValue("@id", id);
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
