using System.Globalization;
using MySqlConnector;
using TravelHub.Api.Data;
using TravelHub.Api.Features.Bookings;
using TravelHub.Api.Features.Forecast;
using static TravelHub.Api.Tests.LocalTestDatabase;

namespace TravelHub.Api.Tests;

/// <summary>
/// Booking curves read from the real database: the simulated history of migration 031 comes back as curves, and a
/// paid tour order shows up in "paid now" of its departure (counted from payments.paid_at), while an unpaid one does
/// not. Deletes its orders. Opt-in (see <see cref="LocalTestDatabase"/>); needs the seed of forecast-history.mjs.
/// </summary>
[Collection(LocalTestDatabase.Collection)]
public sealed class ForecastDatabaseTests
{
    [DatabaseFact]
    public async Task History_and_paid_now_come_from_the_booking_tables()
    {
        var connections = Connections();
        var repository = new ForecastRepository(connections);
        var (customerId, departureId) = await FixturesAsync(connections);
        var (_, bookings, _) = Services(connections);
        var before = (await repository.TargetsAsync(Clock.Today, CancellationToken.None))
            .Single(t => t.DepartureId == ulong.Parse(departureId, CultureInfo.InvariantCulture));
        var paid = await bookings.CreateTourAsync(customerId, new CreateTourBookingRequest(departureId, 2, 0, [
            new PassengerInput("Khách Dự Báo Một", PassengerType.Adult, null),
            new PassengerInput("Khách Dự Báo Hai", PassengerType.Adult, null)]), CancellationToken.None);
        var unpaid = await bookings.CreateTourAsync(customerId, new CreateTourBookingRequest(departureId, 1, 0, [
            new PassengerInput("Khách Chưa Trả", PassengerType.Adult, null)]), CancellationToken.None);
        try
        {
            await PayAsync(connections, paid.Id, paid.Total);
            var after = (await repository.TargetsAsync(Clock.Today, CancellationToken.None))
                .Single(t => t.DepartureId == before.DepartureId);
            var history = await repository.HistoryAsync(Clock.Today, CancellationToken.None);

            Assert.Equal(before.PaidNow + 2, after.PaidNow);
            Assert.Contains(history, c => c.IsSimulated);
            Assert.All(history, c => Assert.True(c.DepartureDate < Clock.Today));
            Assert.All(history.Where(c => c.IsSimulated).Take(50), c =>
                Assert.Equal(c.Points.OrderByDescending(p => p.DaysBefore).Select(p => p.CumulativePaid),
                    c.Points.OrderByDescending(p => p.DaysBefore).Select(p => p.CumulativePaid).Order()));
        }
        finally
        {
            await DeleteBookingAsync(connections, paid.Id, departureId, seats: 2);
            await DeleteBookingAsync(connections, unpaid.Id, departureId, seats: 1);
        }
    }

    private static async Task PayAsync(MySqlConnectionFactory connections, string bookingId, decimal total)
    {
        await using var connection = await connections.OpenAsync(CancellationToken.None);
        await using var command = new MySqlCommand($"""
            INSERT INTO payments (booking_id, provider, amount, status, paid_at)
            VALUES (@id, 'vnpay', {total.ToString(CultureInfo.InvariantCulture)}, 'succeeded', UTC_TIMESTAMP(6));
            UPDATE booking_items SET status = 'confirmed' WHERE booking_id = @id;
            """, connection);
        command.Parameters.AddWithValue("@id", bookingId);
        await command.ExecuteNonQueryAsync();
    }
}
