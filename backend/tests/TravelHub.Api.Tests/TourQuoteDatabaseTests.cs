using MySqlConnector;
using TravelHub.Api.Features.Bookings;
using static TravelHub.Api.Tests.LocalTestDatabase;

namespace TravelHub.Api.Tests;

/// <summary>
/// The checkout's "Xác nhận" step shows the quote; the order must then cost exactly that. Real database, opt-in
/// (see <see cref="LocalTestDatabase"/>); needs the demo promotion DEMOGIAM10 (10%, orders from 3,000,000 ₫).
/// </summary>
[Collection(LocalTestDatabase.Collection)]
public sealed class TourQuoteDatabaseTests
{
    private const string DemoPromotion = "DEMOGIAM10";
    private const decimal DemoPromotionMinimum = 3_000_000m;

    [DatabaseFact]
    public async Task Quote_equals_the_order_created_from_the_same_input_and_takes_nothing()
    {
        var connections = Connections();
        var (customerId, departureId) = await FixturesAsync(connections, DemoPromotionMinimum);
        var (_, bookings, _) = Services(connections);
        var before = await StateAsync(connections, departureId);

        var quote = await bookings.QuoteTourAsync(customerId,
            new TourQuoteRequest(departureId, 1, 0, PromotionCode: DemoPromotion), CancellationToken.None);
        Assert.Equal(before, await StateAsync(connections, departureId));
        Assert.True(quote.Discount > 0, "the demo promotion should apply");

        var booking = await bookings.CreateTourAsync(customerId, new CreateTourBookingRequest(departureId, 1, 0,
                [new PassengerInput("Khách Thử Báo Giá", PassengerType.Adult, null)], PromotionCode: DemoPromotion),
            CancellationToken.None);
        try
        {
            Assert.Equal(quote.Total, booking.Total);
            Assert.Equal(quote.Subtotal, booking.Subtotal);
            Assert.Equal(quote.Discount, booking.DiscountTotal);
            Assert.Equal(quote.PriceLines, booking.PriceLines);
            Assert.Equal(before.SeatsLeft, quote.SeatsLeft);
        }
        finally
        {
            await DeleteBookingAsync(connections, booking.Id, departureId, seats: 1);
        }
    }

    private sealed record DepartureAndPromotion(int SeatsLeft, int PromotionUses);

    /// <summary>A quote must hold no seat and take no promotion use.</summary>
    private static async Task<DepartureAndPromotion> StateAsync(Data.MySqlConnectionFactory connections,
        string departureId)
    {
        await using var connection = await connections.OpenAsync(CancellationToken.None);
        await using var command = new MySqlCommand("""
            SELECT (SELECT capacity - reserved_seats FROM tour_departures WHERE id = @departure),
                (SELECT used_count FROM promotions WHERE code = @code)
            """, connection);
        command.Parameters.AddWithValue("@departure", departureId);
        command.Parameters.AddWithValue("@code", DemoPromotion);
        await using var reader = await command.ExecuteReaderAsync();
        await reader.ReadAsync();
        return new DepartureAndPromotion(Convert.ToInt32(reader.GetValue(0)), Convert.ToInt32(reader.GetValue(1)));
    }
}
