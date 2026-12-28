using System.Globalization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MySqlConnector;
using TravelHub.Api.Common.Email;
using TravelHub.Api.Common.Time;
using TravelHub.Api.Configuration;
using TravelHub.Api.Data;
using TravelHub.Api.Features.Bookings;

namespace TravelHub.Api.Tests;

/// <summary>A fact reported as skipped, not passed, unless SAIHANH_DB_TESTS=1 opts in to writing the database.</summary>
public sealed class DatabaseFactAttribute : FactAttribute
{
    public DatabaseFactAttribute()
    {
        if (Environment.GetEnvironmentVariable(LocalTestDatabase.OptInVariable) != "1")
            Skip = $"Writes the local database; set {LocalTestDatabase.OptInVariable}=1 to run.";
    }
}

/// <summary>
/// Every database test class joins this collection, so they run one after another: several borrow the same real
/// departure (and change its capacity or minimum for a moment), which races when xUnit runs classes in parallel.
/// </summary>
[CollectionDefinition(LocalTestDatabase.Collection, DisableParallelization = true)]
public sealed class LocalDatabaseCollection;

/// <summary>
/// The API's own database settings (user-secrets), refused unless the database is on this machine: these tests
/// write rows, so they must never reach a shared or cloud database. Each test deletes the orders it created.
/// Run: SAIHANH_DB_TESTS=1 dotnet test --filter Database (back the database up first).
/// </summary>
public static class LocalTestDatabase
{
    public const string OptInVariable = "SAIHANH_DB_TESTS";
    public const string Collection = "Local database";
    public const string DemoCustomerEmail = "demo01@saihanh.example";
    private static readonly string[] LocalHosts = ["127.0.0.1", "localhost"];

    public static MySqlConnectionFactory Connections()
    {
        var config = new ConfigurationBuilder().AddUserSecrets(typeof(BookingService).Assembly)
            .AddEnvironmentVariables().Build();
        var database = config.GetSection("Database").Get<DatabaseOptions>() ?? new DatabaseOptions();
        if (!LocalHosts.Contains(database.Host))
            throw new InvalidOperationException($"{OptInVariable} only runs against a database on this machine.");
        return new MySqlConnectionFactory(Options.Create(database));
    }

    public static (BookingRepository Repository, BookingService Bookings, BookingEmailNotifier Emails) Services(
        MySqlConnectionFactory connections)
    {
        var repository = new BookingRepository(connections);
        var emails = new BookingEmailNotifier(repository, new SilentEmailSender(), Options.Create(new EmailOptions()),
            NullLogger<BookingEmailNotifier>.Instance);
        var bookings = new BookingService(repository, Clock, Options.Create(new BookingOptions()),
            Options.Create(new SePayOptions()), emails, NullLogger<BookingService>.Instance);
        return (repository, bookings, emails);
    }

    public static readonly VietnamClock Clock = new(TimeProvider.System);

    /// <summary>The demo customer and the furthest open departure with a free seat and an adult fare of at least
    /// <paramref name="minAdultPrice"/> (so a demo promotion's minimum order is met).</summary>
    public static async Task<(ulong Customer, string Departure)> FixturesAsync(MySqlConnectionFactory connections,
        decimal minAdultPrice = 0)
    {
        await using var connection = await connections.OpenAsync(CancellationToken.None);
        await using var command = new MySqlCommand("""
            SELECT (SELECT id FROM users WHERE email = @email),
                (SELECT id FROM tour_departures d WHERE status = 'open' AND departure_date > CURDATE() + INTERVAL 3 DAY
                    AND capacity - reserved_seats >= 1 AND adult_price >= @minPrice
                    AND EXISTS (SELECT 1 FROM tours t WHERE t.id = d.tour_id AND t.status = 'published')
                    ORDER BY departure_date DESC LIMIT 1)
            """, connection);
        command.Parameters.AddWithValue("@email", DemoCustomerEmail);
        command.Parameters.AddWithValue("@minPrice", minAdultPrice);
        await using var reader = await command.ExecuteReaderAsync();
        await reader.ReadAsync();
        if (reader.IsDBNull(0) || reader.IsDBNull(1))
            throw new InvalidOperationException("Needs the demo seed (demo01) and an open departure with a free seat.");
        return (Convert.ToUInt64(reader.GetValue(0)),
            Convert.ToString(reader.GetValue(1), CultureInfo.InvariantCulture)!);
    }

    /// <summary>
    /// Sets the departure's sales cut-off (migration 026) and returns the old value to restore. Tests that book a
    /// departure leaving within the default 2 days use 0, the old "until the day before" rule.
    /// </summary>
    public static async Task<int> SetSalesCloseDaysAsync(MySqlConnectionFactory connections, string departureId,
        int days)
    {
        await using var connection = await connections.OpenAsync(CancellationToken.None);
        await using var read = new MySqlCommand("SELECT sales_close_days FROM tour_departures WHERE id = @id",
            connection);
        read.Parameters.AddWithValue("@id", departureId);
        var old = Convert.ToInt32(await read.ExecuteScalarAsync());
        await using var write = new MySqlCommand("UPDATE tour_departures SET sales_close_days = @days WHERE id = @id",
            connection);
        write.Parameters.AddWithValue("@days", days);
        write.Parameters.AddWithValue("@id", departureId);
        await write.ExecuteNonQueryAsync();
        return old;
    }

    public static async Task<long> CountAsync(MySqlConnectionFactory connections, string sql, string bookingId)
    {
        await using var connection = await connections.OpenAsync(CancellationToken.None);
        await using var command = new MySqlCommand(sql, connection);
        command.Parameters.AddWithValue("@id", bookingId);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    /// <summary>
    /// Children first (no cascading keys). The seats go back to the departure and an unreleased promotion use goes
    /// back to its quota, so the database ends as it began.
    /// </summary>
    public static async Task DeleteBookingAsync(MySqlConnectionFactory connections, string bookingId,
        string departureId, int seats)
    {
        await using var connection = await connections.OpenAsync(CancellationToken.None);
        await using var transaction = await connection.BeginTransactionAsync();
        string[] statements =
        [
            "UPDATE promotions p JOIN promotion_redemptions r ON r.promotion_id = p.id"
                + " SET p.used_count = p.used_count - 1 WHERE r.booking_id = @id AND r.released_at IS NULL",
            "DELETE FROM promotion_redemptions WHERE booking_id = @id",
            "DELETE r FROM refunds r JOIN payments p ON p.id = r.payment_id WHERE p.booking_id = @id",
            "DELETE FROM payments WHERE booking_id = @id",
            "DELETE t FROM tour_tickets t JOIN booking_items i ON i.id = t.booking_item_id WHERE i.booking_id = @id",
            "DELETE p FROM booking_passengers p JOIN booking_items i ON i.id = p.booking_item_id"
                + " WHERE i.booking_id = @id",
            "DELETE d FROM tour_booking_details d JOIN booking_items i ON i.id = d.booking_item_id"
                + " WHERE i.booking_id = @id",
            "DELETE FROM booking_items WHERE booking_id = @id",
            "DELETE FROM bookings WHERE id = @id",
            "UPDATE tour_departures SET reserved_seats = reserved_seats - @seats WHERE id = @departure",
        ];
        foreach (var sql in statements)
        {
            await using var command = new MySqlCommand(sql, connection, transaction);
            command.Parameters.AddWithValue("@id", bookingId);
            command.Parameters.AddWithValue("@departure", departureId);
            command.Parameters.AddWithValue("@seats", seats);
            await command.ExecuteNonQueryAsync();
        }
        await transaction.CommitAsync();
    }

    private sealed class SilentEmailSender : IEmailSender
    {
        public Task<bool> SendAsync(EmailMessage message, CancellationToken ct) => Task.FromResult(true);
    }
}
