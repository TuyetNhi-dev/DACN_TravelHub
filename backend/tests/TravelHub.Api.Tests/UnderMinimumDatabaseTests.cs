using System.Globalization;
using MySqlConnector;
using TravelHub.Api.Data;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Admin.Departures;
using TravelHub.Api.Features.Bookings;
using static TravelHub.Api.Tests.LocalTestDatabase;

namespace TravelHub.Api.Tests;

/// <summary>
/// "Lịch sắp đi chưa đủ khách" counts confirmed guests only, follows the operating branch, and skips guaranteed
/// departures. Borrows one real open departure of the next 7 days and puts its minimum and status back afterwards.
/// Real database, opt-in (see <see cref="LocalTestDatabase"/>).
/// </summary>
[Collection(LocalTestDatabase.Collection)]
public sealed class UnderMinimumDatabaseTests
{
    [DatabaseFact]
    public async Task Only_confirmed_guests_count_the_branch_scope_applies_and_guaranteed_departures_are_skipped()
    {
        var connections = Connections();
        var today = Clock.Today;
        var departure = await SoonDepartureAsync(connections, today);
        var (customerId, _) = await FixturesAsync(connections);
        var (_, bookings, _) = Services(connections);
        var repository = new UnderMinimumRepository(connections);
        var own = new ScopeSet(false, new HashSet<ulong> { departure.Branch });
        var other = new ScopeSet(false, new HashSet<ulong> { departure.Branch == 1 ? 2UL : 1UL });
        BookingDetailDto? hold = null;
        int? closeDays = null;
        try
        {
            closeDays = await SetSalesCloseDaysAsync(connections, departure.Id, 0);
            await SetAsync(connections, departure.Id, departure.Confirmed + 1, "open");
            // An unpaid hold takes a seat but is not a confirmed guest: still under the minimum.
            hold = await bookings.CreateTourAsync(customerId, new CreateTourBookingRequest(departure.Id, 1, 0,
                [new PassengerInput("Khách Thử Tối Thiểu", PassengerType.Adult, null)]), CancellationToken.None);
            var listed = Assert.Single(await repository.ListAsync(own, today, CancellationToken.None),
                d => d.DepartureId == departure.Id);
            Assert.Equal((departure.Confirmed, departure.Confirmed + 1), (listed.ConfirmedGuests, listed.MinGuests));
            Assert.DoesNotContain(await repository.ListAsync(other, today, CancellationToken.None),
                d => d.DepartureId == departure.Id);

            await SetAsync(connections, departure.Id, departure.Confirmed + 1, "guaranteed");
            Assert.DoesNotContain(await repository.ListAsync(own, today, CancellationToken.None),
                d => d.DepartureId == departure.Id);

            await SetAsync(connections, departure.Id, Math.Max(departure.Confirmed, 1), "open");
            Assert.Equal(departure.Confirmed == 0,
                (await repository.ListAsync(ScopeSet.Everything, today, CancellationToken.None))
                .Any(d => d.DepartureId == departure.Id));
        }
        finally
        {
            if (hold is not null) await DeleteBookingAsync(connections, hold.Id, departure.Id, seats: 1);
            await SetAsync(connections, departure.Id, departure.MinGuests, "open");
            if (closeDays is { } days) await SetSalesCloseDaysAsync(connections, departure.Id, days);
        }
    }

    private sealed record SoonDeparture(string Id, ulong Branch, int MinGuests, int Confirmed);

    /// <summary>An open departure of the next 7 days with a free seat (so a hold can be made on it).</summary>
    private static async Task<SoonDeparture> SoonDepartureAsync(MySqlConnectionFactory connections, DateOnly today)
    {
        await using var connection = await connections.OpenAsync(CancellationToken.None);
        await using var command = new MySqlCommand("""
            SELECT d.id, d.operating_branch_id, d.min_guests,
                (SELECT COALESCE(SUM(td.adult_count + td.child_count), 0) FROM tour_booking_details td
                 JOIN booking_items i ON i.id = td.booking_item_id
                 WHERE td.tour_departure_id = d.id AND i.status IN ('confirmed', 'completed')) AS confirmed
            FROM tour_departures d
            WHERE d.status = 'open' AND d.departure_date > @today AND d.departure_date <= @until
                AND d.capacity - d.reserved_seats >= 1
                AND EXISTS (SELECT 1 FROM tours t WHERE t.id = d.tour_id AND t.status = 'published')
            ORDER BY d.departure_date, d.id LIMIT 1
            """, connection);
        command.Parameters.AddWithValue("@today", today);
        command.Parameters.AddWithValue("@until", today.AddDays(UnderMinimumRules.Days));
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
            throw new InvalidOperationException("Needs an open departure with a free seat in the next 7 days.");
        return new SoonDeparture(Convert.ToString(reader.GetValue(0), CultureInfo.InvariantCulture)!,
            Convert.ToUInt64(reader.GetValue(1)), Convert.ToInt32(reader.GetValue(2)),
            Convert.ToInt32(reader.GetValue(3)));
    }

    private static async Task SetAsync(MySqlConnectionFactory connections, string departureId, int minGuests,
        string status)
    {
        await using var connection = await connections.OpenAsync(CancellationToken.None);
        await using var command = new MySqlCommand(
            "UPDATE tour_departures SET min_guests = @min, status = @status WHERE id = @id", connection);
        command.Parameters.AddWithValue("@min", minGuests);
        command.Parameters.AddWithValue("@status", status);
        command.Parameters.AddWithValue("@id", departureId);
        await command.ExecuteNonQueryAsync();
    }
}
