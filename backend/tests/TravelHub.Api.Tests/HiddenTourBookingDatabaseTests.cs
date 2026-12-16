using Microsoft.AspNetCore.Http;
using MySqlConnector;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Data;
using TravelHub.Api.Features.Bookings;
using static TravelHub.Api.Tests.LocalTestDatabase;

namespace TravelHub.Api.Tests;

/// <summary>
/// A hidden tour ("Ẩn", status paused) has no page, so a direct API call with one of its departure ids must not quote
/// or book it either, and no seat may move. Borrows one real departure's tour and puts its status back afterwards.
/// Real database, opt-in (see <see cref="LocalTestDatabase"/>).
/// </summary>
[Collection(LocalTestDatabase.Collection)]
public sealed class HiddenTourBookingDatabaseTests
{
    [DatabaseFact]
    public async Task Hidden_tour_cannot_be_quoted_or_booked_and_keeps_its_seats()
    {
        var connections = Connections();
        var (customerId, departureId) = await FixturesAsync(connections);
        var (_, bookings, _) = Services(connections);
        var reservedBefore = await ReservedAsync(connections, departureId);
        await SetTourStatusAsync(connections, departureId, "paused");
        try
        {
            var quote = await Assert.ThrowsAsync<ApiException>(() => bookings.QuoteTourAsync(customerId,
                new TourQuoteRequest(departureId, 1, 0), CancellationToken.None));
            var create = await Assert.ThrowsAsync<ApiException>(() => bookings.CreateTourAsync(customerId,
                new CreateTourBookingRequest(departureId, 1, 0,
                    [new PassengerInput("Khách Thử Tour Ẩn", PassengerType.Adult, null)]), CancellationToken.None));

            Assert.Equal(StatusCodes.Status404NotFound, quote.StatusCode);
            Assert.Equal(StatusCodes.Status404NotFound, create.StatusCode);
            Assert.Equal(reservedBefore, await ReservedAsync(connections, departureId));
        }
        finally
        {
            await SetTourStatusAsync(connections, departureId, "published");
        }
    }

    private static async Task<int> ReservedAsync(MySqlConnectionFactory connections, string departureId)
    {
        await using var connection = await connections.OpenAsync(CancellationToken.None);
        await using var command = new MySqlCommand(
            "SELECT reserved_seats FROM tour_departures WHERE id = @id", connection);
        command.Parameters.AddWithValue("@id", departureId);
        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    private static async Task SetTourStatusAsync(MySqlConnectionFactory connections, string departureId,
        string status)
    {
        await using var connection = await connections.OpenAsync(CancellationToken.None);
        await using var command = new MySqlCommand(
            "UPDATE tours t JOIN tour_departures d ON d.tour_id = t.id SET t.status = @status WHERE d.id = @id",
            connection);
        command.Parameters.AddWithValue("@status", status);
        command.Parameters.AddWithValue("@id", departureId);
        await command.ExecuteNonQueryAsync();
    }
}
