using TravelHub.Api.Features.Admin.Departures;
using TravelHub.Api.Features.Bookings;
using static TravelHub.Api.Tests.LocalTestDatabase;

namespace TravelHub.Api.Tests;

/// <summary>
/// A passenger note typed at checkout is stored once, cleaned, and read back on the customer's order and the
/// group list. Real database (needs migration 025), opt-in (see <see cref="LocalTestDatabase"/>).
/// </summary>
[Collection(LocalTestDatabase.Collection)]
public sealed class PassengerNoteDatabaseTests
{
    [DatabaseFact]
    public async Task Note_is_saved_cleaned_and_shown_on_the_order_and_the_group_list()
    {
        var connections = Connections();
        var (customerId, departureId) = await FixturesAsync(connections);
        var (repository, bookings, _) = Services(connections);
        var booking = await bookings.CreateTourAsync(customerId, new CreateTourBookingRequest(departureId, 1, 0,
            [new PassengerInput("Khách Thử Ghi Chú", PassengerType.Adult, null, " Ăn chay,\n dị ứng hải sản ")]),
            CancellationToken.None);
        try
        {
            var row = await repository.FindDetailAsync(ulong.Parse(booking.Id), CancellationToken.None);
            Assert.Equal("Ăn chay, dị ứng hải sản", Assert.Single(row!.Passengers).Note);

            var manifest = await new ManifestRepository(connections).ListBookingsAsync(ulong.Parse(departureId),
                CancellationToken.None);
            var line = Assert.Single(manifest, b => b.BookingId == booking.Id);
            Assert.Equal("Ăn chay, dị ứng hải sản", Assert.Single(line.Passengers).Note);
        }
        finally
        {
            await DeleteBookingAsync(connections, booking.Id, departureId, seats: 1);
        }
    }
}
