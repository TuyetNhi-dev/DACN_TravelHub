using MySqlConnector;
using TravelHub.Api.Data;
using TravelHub.Api.Features.Bookings;
using static TravelHub.Api.Tests.LocalTestDatabase;

namespace TravelHub.Api.Tests;

/// <summary>
/// The program sold with a tour order stays as it was when the tour is edited afterwards; an order without a saved
/// program (placed before plan-biz-6, 6a) shows the current one, marked as such. Puts the itinerary title back and
/// deletes its order. Real database, opt-in (see <see cref="LocalTestDatabase"/>).
/// </summary>
[Collection(LocalTestDatabase.Collection)]
public sealed class TourProgramDatabaseTests
{
    private const string Edited = "Tiêu đề sửa sau khi đặt (test)";

    [DatabaseFact]
    public async Task Editing_the_itinerary_after_booking_leaves_the_order_program_unchanged()
    {
        var connections = Connections();
        var (customerId, departureId) = await FixturesAsync(connections);
        var (repository, bookings, _) = Services(connections);
        var booking = await bookings.CreateTourAsync(customerId, new CreateTourBookingRequest(departureId, 1, 0,
            [new PassengerInput("Khách Thử Chương Trình", PassengerType.Adult, null)]), CancellationToken.None);
        var id = ulong.Parse(booking.Id, System.Globalization.CultureInfo.InvariantCulture);
        var (dayId, title) = await FirstDayAsync(connections, departureId);
        try
        {
            await ExecuteAsync(connections, "UPDATE tour_itinerary_days SET title = @title WHERE id = @id",
                ("@title", Edited), ("@id", dayId));

            var sold = (await repository.FindDetailAsync(id, CancellationToken.None))!.Program!;
            Assert.False(sold.IsCurrent);
            Assert.Equal(title, sold.Itinerary[0].Title);

            // An order placed before 6a has no program in its snapshot: it reads today's program.
            await ExecuteAsync(connections, "UPDATE booking_items SET price_snapshot = JSON_REMOVE(price_snapshot,"
                + " '$.program') WHERE booking_id = @id", ("@id", id));
            var current = (await repository.FindDetailAsync(id, CancellationToken.None))!.Program!;
            Assert.True(current.IsCurrent);
            Assert.Equal(Edited, current.Itinerary[0].Title);
        }
        finally
        {
            await ExecuteAsync(connections, "UPDATE tour_itinerary_days SET title = @title WHERE id = @id",
                ("@title", title), ("@id", dayId));
            await DeleteBookingAsync(connections, booking.Id, departureId, seats: 1);
        }
    }

    private static async Task<(ulong Id, string Title)> FirstDayAsync(MySqlConnectionFactory connections,
        string departureId)
    {
        await using var connection = await connections.OpenAsync(CancellationToken.None);
        await using var command = new MySqlCommand("""
            SELECT x.id, x.title FROM tour_itinerary_days x JOIN tour_departures d ON d.tour_id = x.tour_id
            WHERE d.id = @departure ORDER BY x.day_number LIMIT 1
            """, connection);
        command.Parameters.AddWithValue("@departure", departureId);
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) throw new InvalidOperationException("The borrowed tour has no itinerary.");
        return (reader.GetUInt64(0), reader.GetString(1));
    }

    private static async Task ExecuteAsync(MySqlConnectionFactory connections, string sql,
        params (string Name, object Value)[] parameters)
    {
        await using var connection = await connections.OpenAsync(CancellationToken.None);
        await using var command = new MySqlCommand(sql, connection);
        foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value);
        await command.ExecuteNonQueryAsync();
    }
}
