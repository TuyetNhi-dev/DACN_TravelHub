using MySqlConnector;
using TravelHub.Api.Data;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Admin.Dashboard;
using TravelHub.Api.Features.AdminStats;
using TravelHub.Api.Features.Bookings;
using static TravelHub.Api.Tests.LocalTestDatabase;

namespace TravelHub.Api.Tests;

/// <summary>
/// Revenue = succeeded payments minus succeeded refunds of those payments, per selling branch. Two orders are moved
/// into March 2001 (no other data there) so the sums are exact. Real database, opt-in (see
/// <see cref="LocalTestDatabase"/>).
/// </summary>
[Collection(LocalTestDatabase.Collection)]
public sealed class AdminStatsDatabaseTests
{
    private const ulong Hanoi = 1;
    private const ulong HoChiMinh = 3;
    private static readonly DateTime Start = new(2001, 2, 28, 17, 0, 0, DateTimeKind.Utc); // 01/03/2001 00:00 VN
    private static readonly DateTime End = new(2001, 3, 31, 17, 0, 0, DateTimeKind.Utc);

    [DatabaseFact]
    public async Task Revenue_skips_duplicate_payments_and_their_refunds_and_follows_the_selling_branch()
    {
        var connections = Connections();
        var (customerId, departureId) = await FixturesAsync(connections);
        var (_, bookings, _) = Services(connections);
        var hanoi = await CreateAsync(bookings, customerId, departureId);
        var saigon = await CreateAsync(bookings, customerId, departureId);
        try
        {
            await MoveAsync(connections, hanoi.Id, Hanoi);
            await MoveAsync(connections, saigon.Id, HoChiMinh);
            var paid = await PayAsync(connections, hanoi.Id, 1_000_000, "succeeded", "2001-03-10 04:00:00");
            var duplicate = await PayAsync(connections, hanoi.Id, 1_000_000, "refund_needed", "2001-03-10 05:00:00");
            var saigonPaid = await PayAsync(connections, saigon.Id, 2_000_000, "succeeded", "2001-03-11 04:00:00");
            await RefundAsync(connections, paid, 300_000, "succeeded", "2001-03-15 04:00:00");
            await RefundAsync(connections, duplicate, 1_000_000, "succeeded", "2001-03-12 04:00:00");
            await RefundAsync(connections, saigonPaid, 50_000, "pending", "2001-03-12 04:00:00");
            var repository = new AdminStatsRepository(connections);
            var hanoiOnly = Filter(new ScopeSet(false, new HashSet<ulong> { Hanoi }));
            var everywhere = Filter(ScopeSet.Everything);

            Assert.Equal(1_000_000m, await repository.CollectedAsync(hanoiOnly, CancellationToken.None));
            Assert.Equal(300_000m, await repository.RefundedAsync(hanoiOnly, CancellationToken.None));
            Assert.Equal(3_000_000m, await repository.CollectedAsync(everywhere, CancellationToken.None));
            Assert.Equal(300_000m, await repository.RefundedAsync(everywhere, CancellationToken.None));
            var refundedByDay = await repository.RefundedByBucketAsync(hanoiOnly, "%Y-%m-%d", CancellationToken.None);
            Assert.Equal(300_000m, Assert.Single(refundedByDay, pair => pair.Key == "2001-03-15").Value);
            var hanoiOrders = await repository.OrderTotalsAsync(hanoiOnly, CancellationToken.None);
            Assert.Equal((1, 1, 0, 1), (hanoiOrders.Orders, hanoiOrders.Confirmed, hanoiOrders.Cancelled,
                hanoiOrders.PaidOrders));
            Assert.Equal(2, (await repository.OrderTotalsAsync(everywhere, CancellationToken.None)).Orders);
            var hanoiTop = Assert.Single(await repository.TopToursAsync(hanoiOnly, 10, CancellationToken.None));
            Assert.Equal((1_000_000m, 1), (hanoiTop.Revenue, hanoiTop.Guests));
            var allTop = Assert.Single(await repository.TopToursAsync(everywhere, 10, CancellationToken.None));
            Assert.Equal((3_000_000m, 2), (allTop.Revenue, allTop.Guests));
            var provider = Assert.Single(await repository.CollectedByProviderAsync(everywhere, CancellationToken.None));
            Assert.Equal(("mock", 3_000_000m), (provider.Key, provider.Amount));
            var status = Assert.Single(await repository.OrdersByStatusAsync(everywhere, CancellationToken.None));
            Assert.Equal(("confirmed", 2), (status.Key, status.Count));
            // The dashboard shows the same net revenue as the statistics page: collected minus refunded.
            var dashboard = new DashboardRepository(connections);
            var hanoiNet = await dashboard.RevenueByRegionAsync(hanoiOnly.Scope, Start, End, CancellationToken.None);
            Assert.Equal(700_000m, hanoiNet.Values.Sum());
            var allNet = await dashboard.RevenueByRegionAsync(ScopeSet.Everything, Start, End,
                CancellationToken.None);
            Assert.Equal(2_700_000m, allNet.Values.Sum());
            var today = Clock.Today;
            var lowFill = await repository.LowFillDeparturesAsync(ScopeSet.Everything, today, today.AddDays(14), 30,
                20, CancellationToken.None);
            Assert.All(lowFill, row => Assert.True(row.FillPercent < 30 && row.DepartureDate >= today
                && row.DepartureDate <= today.AddDays(14)));
        }
        finally
        {
            await DeleteBookingAsync(connections, hanoi.Id, departureId, seats: 1);
            await DeleteBookingAsync(connections, saigon.Id, departureId, seats: 1);
        }
    }

    private static StatsFilter Filter(ScopeSet scope) => new(scope, null, Start, End);

    private static Task<BookingDetailDto> CreateAsync(BookingService bookings, ulong customerId, string departureId) =>
        bookings.CreateTourAsync(customerId, new CreateTourBookingRequest(departureId, 1, 0,
            [new PassengerInput("Khách Thử Thống Kê", PassengerType.Adult, null)]), CancellationToken.None);

    /// <summary>Confirmed at once, so the hold-expiry job of a running API never touches it.</summary>
    private static async Task MoveAsync(MySqlConnectionFactory connections, string bookingId, ulong branchId)
    {
        await ExecuteAsync(connections, """
            UPDATE bookings SET created_at = '2001-03-10 03:00:00', selling_branch_id = @branch WHERE id = @id;
            UPDATE booking_items SET status = 'confirmed' WHERE booking_id = @id;
            """, ("@id", bookingId), ("@branch", branchId));
    }

    private static async Task<ulong> PayAsync(MySqlConnectionFactory connections, string bookingId, decimal amount,
        string status, string paidAtUtc)
    {
        await ExecuteAsync(connections, """
            INSERT INTO payments (booking_id, provider, amount, status, paid_at)
            VALUES (@id, 'mock', @amount, @status, @paidAt)
            """, ("@id", bookingId), ("@amount", amount), ("@status", status), ("@paidAt", paidAtUtc));
        return await LastIdAsync(connections, "SELECT MAX(id) FROM payments WHERE booking_id = @id", bookingId);
    }

    private static Task RefundAsync(MySqlConnectionFactory connections, ulong paymentId, decimal amount, string status,
        string createdAtUtc) =>
        ExecuteAsync(connections, """
            INSERT INTO refunds (payment_id, amount, status, created_at) VALUES (@payment, @amount, @status, @createdAt)
            """, ("@payment", paymentId), ("@amount", amount), ("@status", status), ("@createdAt", createdAtUtc));

    private static async Task ExecuteAsync(MySqlConnectionFactory connections, string sql,
        params (string Name, object Value)[] parameters)
    {
        await using var connection = await connections.OpenAsync(CancellationToken.None);
        await using var command = new MySqlCommand(sql, connection);
        foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<ulong> LastIdAsync(MySqlConnectionFactory connections, string sql, string bookingId) =>
        (ulong)await CountAsync(connections, sql, bookingId);
}
