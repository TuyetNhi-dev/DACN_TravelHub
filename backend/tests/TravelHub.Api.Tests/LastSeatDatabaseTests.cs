using System.Globalization;
using Microsoft.AspNetCore.Http;
using MySqlConnector;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Data;
using TravelHub.Api.Features.Bookings;
using static TravelHub.Api.Tests.LocalTestDatabase;

namespace TravelHub.Api.Tests;

/// <summary>
/// "Không bán quá số chỗ": two customers confirm the last seat at the same moment; exactly one gets it, the other
/// a 409, and the departure never holds more than its capacity. Borrows one real open departure, shrinks it to one
/// free seat and puts its capacity and minimum back afterwards. Real database, opt-in
/// (see <see cref="LocalTestDatabase"/>); needs demo03.
/// </summary>
[Collection(LocalTestDatabase.Collection)]
public sealed class LastSeatDatabaseTests
{
    private const string SecondCustomerEmail = "demo03@saihanh.example";

    [DatabaseFact]
    public async Task Two_customers_racing_for_the_last_seat_get_one_order_and_one_409()
    {
        var connections = Connections();
        var (firstCustomer, departureId) = await FixturesAsync(connections);
        var secondCustomer = await CustomerIdAsync(connections, SecondCustomerEmail);
        var (_, bookings, _) = Services(connections);
        var (capacity, reserved, minGuests) = await SeatsAsync(connections, departureId);
        Attempt[] results = [];
        // The schema keeps min_guests <= capacity, so the minimum shrinks with the capacity for the test.
        await SetSeatsAsync(connections, departureId, reserved + 1, Math.Min(minGuests, reserved + 1));
        try
        {
            results = await Task.WhenAll(new[] { firstCustomer, secondCustomer }
                .Select(customer => TryBookAsync(bookings, customer, departureId)));
            Assert.Single(results, r => r.Booking is not null);
            var loser = Assert.Single(results, r => r.Booking is null);
            Assert.Equal(StatusCodes.Status409Conflict, loser.Error?.StatusCode);
            var after = await SeatsAsync(connections, departureId);
            Assert.Equal((reserved + 1, reserved + 1), (after.Capacity, after.Reserved));
        }
        finally
        {
            foreach (var won in results.Where(r => r.Booking is not null))
                await DeleteBookingAsync(connections, won.Booking!.Id, departureId, seats: 1);
            await SetSeatsAsync(connections, departureId, capacity, minGuests);
        }
    }

    private sealed record Attempt(BookingDetailDto? Booking, ApiException? Error);

    private static async Task<Attempt> TryBookAsync(BookingService bookings, ulong customerId, string departureId)
    {
        try
        {
            var booking = await bookings.CreateTourAsync(customerId, new CreateTourBookingRequest(departureId, 1, 0,
                [new PassengerInput("Khách Thử Chỗ Cuối", PassengerType.Adult, null)]), CancellationToken.None);
            return new Attempt(booking, null);
        }
        catch (ApiException error)
        {
            return new Attempt(null, error);
        }
    }

    private static async Task<ulong> CustomerIdAsync(MySqlConnectionFactory connections, string email)
    {
        await using var connection = await connections.OpenAsync(CancellationToken.None);
        await using var command = new MySqlCommand("SELECT id FROM users WHERE email = @email", connection);
        command.Parameters.AddWithValue("@email", email);
        var id = await command.ExecuteScalarAsync()
            ?? throw new InvalidOperationException($"Needs the demo seed ({email}).");
        return Convert.ToUInt64(id, CultureInfo.InvariantCulture);
    }

    private static async Task<(int Capacity, int Reserved, int MinGuests)> SeatsAsync(
        MySqlConnectionFactory connections, string departureId)
    {
        await using var connection = await connections.OpenAsync(CancellationToken.None);
        await using var command = new MySqlCommand(
            "SELECT capacity, reserved_seats, min_guests FROM tour_departures WHERE id = @id", connection);
        command.Parameters.AddWithValue("@id", departureId);
        await using var reader = await command.ExecuteReaderAsync();
        await reader.ReadAsync();
        return (reader.GetInt32(0), reader.GetInt32(1), reader.GetInt32(2));
    }

    private static async Task SetSeatsAsync(MySqlConnectionFactory connections, string departureId, int capacity,
        int minGuests)
    {
        await using var connection = await connections.OpenAsync(CancellationToken.None);
        await using var command = new MySqlCommand(
            "UPDATE tour_departures SET capacity = @capacity, min_guests = @min WHERE id = @id", connection);
        command.Parameters.AddWithValue("@capacity", capacity);
        command.Parameters.AddWithValue("@min", minGuests);
        command.Parameters.AddWithValue("@id", departureId);
        await command.ExecuteNonQueryAsync();
    }
}
