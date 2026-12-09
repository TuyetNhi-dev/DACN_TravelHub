using System.Globalization;
using System.Net;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MySqlConnector;
using TravelHub.Api.Common.Email;
using TravelHub.Api.Common.Time;
using TravelHub.Api.Configuration;
using TravelHub.Api.Data;
using TravelHub.Api.Features.Bookings;
using TravelHub.Api.Features.Payments;

namespace TravelHub.Api.Tests;

/// <summary>
/// The SePay IPN and the result-page check report the same payment with different transaction ids: it must be
/// recorded once, with no refund. Writes to a real database, so it runs only when SAIHANH_DB_TESTS=1 and the API's
/// configured database is on this machine (never a shared or cloud one); it deletes everything it created.
/// Run: SAIHANH_DB_TESTS=1 dotnet test --filter SePayDatabaseTests (back the database up first).
/// </summary>
public sealed class SePayDatabaseTests
{
    public const string OptInVariable = "SAIHANH_DB_TESTS";
    private const string DemoCustomerEmail = "demo01@saihanh.example";
    private static readonly string[] LocalHosts = ["127.0.0.1", "localhost"];

    [DatabaseFact]
    public async Task Ipn_then_result_page_check_records_one_payment_and_no_refund()
    {
        var database = LocalDatabase();
        var factory = new MySqlConnectionFactory(Options.Create(database));
        var (customerId, departureId) = await FindFixturesAsync(factory);
        var repository = new BookingRepository(factory);
        var clock = new VietnamClock(TimeProvider.System);
        var emails = new BookingEmailNotifier(repository, new SilentEmailSender(), Options.Create(new EmailOptions()),
            NullLogger<BookingEmailNotifier>.Instance);
        var bookings = new BookingService(repository, clock, Options.Create(new BookingOptions()), emails,
            NullLogger<BookingService>.Instance);
        var booking = await bookings.CreateTourAsync(customerId, new CreateTourBookingRequest(departureId, 1, 0,
            [new PassengerInput("Khách Thử SePay", PassengerType.Adult, null)]), CancellationToken.None);
        try
        {
            var options = Options.Create(new SePayOptions
            {
                MerchantId = "m", MerchantSecretKey = "s", IpNSecretKey = "i",
            });
            var orders = new SePayOrderClient(new HttpClient(new OrderDetailHandler(booking)), options,
                NullLogger<SePayOrderClient>.Instance);
            var payments = new BookingPaymentService(repository, bookings, clock,
                NullLogger<BookingPaymentService>.Instance, new VnPayPaymentGateway(Options.Create(new VnPayOptions())),
                new SePayPaymentGateway(options), orders, emails);

            Assert.True(await payments.HandleSePayIpnAsync(Ipn(booking), CancellationToken.None));
            var after = await payments.VerifySePayAsync(customerId, booking.Id, CancellationToken.None);

            Assert.Equal(BookingItemStatus.Confirmed, after.ItemStatus);
            Assert.Equal(1L,
                await CountAsync(factory, "SELECT COUNT(*) FROM payments WHERE booking_id = @id", booking.Id));
            Assert.Equal(0L, await CountAsync(factory, """
                SELECT COUNT(*) FROM refunds r JOIN booking_items i ON i.id = r.booking_item_id
                WHERE i.booking_id = @id
                """, booking.Id));
        }
        finally
        {
            await DeleteBookingAsync(factory, booking.Id, departureId);
        }
    }

    private static DatabaseOptions LocalDatabase()
    {
        var config = new ConfigurationBuilder().AddUserSecrets(typeof(BookingService).Assembly)
            .AddEnvironmentVariables().Build();
        var database = config.GetSection("Database").Get<DatabaseOptions>() ?? new DatabaseOptions();
        if (!LocalHosts.Contains(database.Host))
            throw new InvalidOperationException($"{OptInVariable} only runs against a database on this machine.");
        return database;
    }

    private static async Task<(ulong Customer, string Departure)> FindFixturesAsync(MySqlConnectionFactory factory)
    {
        await using var connection = await factory.OpenAsync(CancellationToken.None);
        await using var command = new MySqlCommand("""
            SELECT (SELECT id FROM users WHERE email = @email),
                (SELECT id FROM tour_departures WHERE status = 'open' AND departure_date > CURDATE() + INTERVAL 3 DAY
                    AND capacity - reserved_seats >= 1 ORDER BY departure_date DESC LIMIT 1)
            """, connection);
        command.Parameters.AddWithValue("@email", DemoCustomerEmail);
        await using var reader = await command.ExecuteReaderAsync();
        await reader.ReadAsync();
        if (reader.IsDBNull(0) || reader.IsDBNull(1))
            throw new InvalidOperationException("Needs the demo seed (demo01) and an open departure with a free seat.");
        return (Convert.ToUInt64(reader.GetValue(0)),
            Convert.ToString(reader.GetValue(1), CultureInfo.InvariantCulture)!);
    }

    private static SePayIpnRequest Ipn(BookingDetailDto booking) => new(1_765_000_000, "ORDER_PAID",
        new SePayOrder("CAPTURED", "VND", Vnd(booking.Total) + ".00", booking.Code),
        new SePayTransaction("ipn-transaction-id", "APPROVED", "PAYMENT", Vnd(booking.Total), "VND", "CARD", "68ba94"));

    private static string Vnd(decimal amount) => amount.ToString("0", CultureInfo.InvariantCulture);

    private static async Task<long> CountAsync(MySqlConnectionFactory factory, string sql, string bookingId)
    {
        await using var connection = await factory.OpenAsync(CancellationToken.None);
        await using var command = new MySqlCommand(sql, connection);
        command.Parameters.AddWithValue("@id", bookingId);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    /// <summary>Children first (no cascading keys); the seat goes back to the departure.</summary>
    private static async Task DeleteBookingAsync(MySqlConnectionFactory factory, string bookingId, string departureId)
    {
        await using var connection = await factory.OpenAsync(CancellationToken.None);
        await using var transaction = await connection.BeginTransactionAsync();
        string[] statements =
        [
            "DELETE r FROM refunds r JOIN payments p ON p.id = r.payment_id WHERE p.booking_id = @id",
            "DELETE FROM payments WHERE booking_id = @id",
            "DELETE t FROM tour_tickets t JOIN booking_items i ON i.id = t.booking_item_id WHERE i.booking_id = @id",
            "DELETE p FROM booking_passengers p JOIN booking_items i ON i.id = p.booking_item_id"
                + " WHERE i.booking_id = @id",
            "DELETE d FROM tour_booking_details d JOIN booking_items i ON i.id = d.booking_item_id"
                + " WHERE i.booking_id = @id",
            "DELETE FROM booking_items WHERE booking_id = @id",
            "DELETE FROM bookings WHERE id = @id",
            "UPDATE tour_departures SET reserved_seats = reserved_seats - 1 WHERE id = @departure",
        ];
        foreach (var sql in statements)
        {
            await using var command = new MySqlCommand(sql, connection, transaction);
            command.Parameters.AddWithValue("@id", bookingId);
            command.Parameters.AddWithValue("@departure", departureId);
            await command.ExecuteNonQueryAsync();
        }
        await transaction.CommitAsync();
    }

    private sealed class SilentEmailSender : IEmailSender
    {
        public Task<bool> SendAsync(EmailMessage message, CancellationToken ct) => Task.FromResult(true);
    }

    /// <summary>SePay's order-detail answer for the order, with a transaction id unlike the IPN's.</summary>
    private sealed class OrderDetailHandler(BookingDetailDto booking) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent($$"""
                    { "data": { "order_invoice_number": "{{booking.Code}}", "order_status": "CAPTURED",
                      "order_amount": "{{Vnd(booking.Total)}}.00", "order_currency": "VND",
                      "transactions": [{ "id": "detail-transaction-id", "payment_method": "CARD",
                        "transaction_type": "PAYMENT", "transaction_amount": "{{Vnd(booking.Total)}}",
                        "transaction_currency": "VND", "transaction_status": "APPROVED" }] } }
                    """, Encoding.UTF8, "application/json"),
            });
    }
}

/// <summary>A fact reported as skipped, not passed, unless SAIHANH_DB_TESTS=1 opts in to writing the database.</summary>
public sealed class DatabaseFactAttribute : FactAttribute
{
    public DatabaseFactAttribute()
    {
        if (Environment.GetEnvironmentVariable(SePayDatabaseTests.OptInVariable) != "1")
            Skip = $"Writes the local database; set {SePayDatabaseTests.OptInVariable}=1 to run.";
    }
}
