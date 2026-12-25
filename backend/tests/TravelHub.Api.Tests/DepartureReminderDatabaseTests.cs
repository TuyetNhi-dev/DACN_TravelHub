using System.Collections.Concurrent;
using System.Globalization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MySqlConnector;
using TravelHub.Api.Common.Email;
using TravelHub.Api.Configuration;
using TravelHub.Api.Data;
using TravelHub.Api.Features.Bookings;
using static TravelHub.Api.Tests.LocalTestDatabase;

namespace TravelHub.Api.Tests;

/// <summary>
/// The reminder goes out exactly once even when two sweeps race, and a failed send leaves the order to the next
/// sweep. Emails go to a fake sender only. Other orders the sweep marks are put back afterwards. Real database
/// (needs migration 025), opt-in (see <see cref="LocalTestDatabase"/>).
/// </summary>
[Collection(LocalTestDatabase.Collection)]
public sealed class DepartureReminderDatabaseTests
{
    [DatabaseFact]
    public async Task Two_racing_sweeps_send_one_reminder_and_a_failed_send_is_not_marked()
    {
        var connections = Connections();
        var (customerId, _) = await FixturesAsync(connections);
        var departureId = await DueDepartureAsync(connections);
        var (repository, bookings, _) = Services(connections);
        // The departure leaves within 2 days, past the default sales cut-off: open its sales for the booking.
        var closeDays = await SetSalesCloseDaysAsync(connections, departureId, 0);
        BookingDetailDto booking;
        try
        {
            booking = await bookings.CreateTourAsync(customerId, new CreateTourBookingRequest(departureId, 1, 0,
                [new PassengerInput("Khách Thử Nhắc Lịch", PassengerType.Adult, null)]), CancellationToken.None);
        }
        finally
        {
            await SetSalesCloseDaysAsync(connections, departureId, closeDays);
        }
        var alreadyDue = await UnmarkedDueItemsAsync(connections);
        try
        {
            await ConfirmAsync(connections, booking.Id);
            var failing = new FakeSender(succeed: false);
            await Service(connections, repository, failing).RunAsync(CancellationToken.None);
            Assert.True(failing.SentFor(booking.Code) >= 1);
            Assert.Null(await SentAtAsync(connections, booking.Id));

            var working = new FakeSender(succeed: true);
            await Task.WhenAll(Service(connections, repository, working).RunAsync(CancellationToken.None),
                Service(connections, repository, working).RunAsync(CancellationToken.None));
            await Service(connections, repository, working).RunAsync(CancellationToken.None);

            Assert.Equal(1, working.SentFor(booking.Code));
            Assert.NotNull(await SentAtAsync(connections, booking.Id));
        }
        finally
        {
            await DeleteBookingAsync(connections, booking.Id, departureId, seats: 1);
            await UnmarkAsync(connections, alreadyDue);
        }
    }

    private static DepartureReminderService Service(MySqlConnectionFactory connections, BookingRepository repository,
        IEmailSender sender)
    {
        var options = Options.Create(new BookingOptions { ReminderDaysBefore = 2 });
        var emails = new BookingEmailNotifier(repository, sender, Options.Create(new EmailOptions()),
            NullLogger<BookingEmailNotifier>.Instance);
        return new DepartureReminderService(new DepartureReminderRepository(connections), emails, Clock, options,
            NullLogger<DepartureReminderService>.Instance);
    }

    /// <summary>An open departure leaving tomorrow or the day after, with a free seat.</summary>
    private static async Task<string> DueDepartureAsync(MySqlConnectionFactory connections)
    {
        var (from, to) = DepartureReminderRules.DueDates(Clock.Today, 2);
        await using var connection = await connections.OpenAsync(CancellationToken.None);
        await using var command = new MySqlCommand("""
            SELECT id FROM tour_departures d
            WHERE status = 'open' AND departure_date BETWEEN @from AND @to AND capacity - reserved_seats >= 1
                AND EXISTS (SELECT 1 FROM tours t WHERE t.id = d.tour_id AND t.status = 'published')
            ORDER BY departure_date, id LIMIT 1
            """, connection);
        command.Parameters.AddWithValue("@from", from);
        command.Parameters.AddWithValue("@to", to);
        var id = await command.ExecuteScalarAsync()
            ?? throw new InvalidOperationException("Needs an open departure with a free seat in the next 2 days.");
        return Convert.ToString(id, CultureInfo.InvariantCulture)!;
    }

    /// <summary>Confirmed tour items with no reminder yet: the sweep will mark them too, so they are restored.</summary>
    private static async Task<IReadOnlyList<ulong>> UnmarkedDueItemsAsync(MySqlConnectionFactory connections)
    {
        await using var connection = await connections.OpenAsync(CancellationToken.None);
        await using var command = new MySqlCommand("""
            SELECT id FROM booking_items
            WHERE service_type = 'tour' AND status = 'confirmed' AND reminder_sent_at IS NULL
            """, connection);
        return await command.ReadAllAsync(r => r.GetUInt64("id"), CancellationToken.None);
    }

    private static async Task UnmarkAsync(MySqlConnectionFactory connections, IReadOnlyList<ulong> itemIds)
    {
        if (itemIds.Count == 0) return;
        await using var connection = await connections.OpenAsync(CancellationToken.None);
        foreach (var id in itemIds)
        {
            await using var command = new MySqlCommand(
                "UPDATE booking_items SET reminder_sent_at = NULL WHERE id = @id", connection);
            command.Parameters.AddWithValue("@id", id);
            await command.ExecuteNonQueryAsync();
        }
    }

    /// <summary>Stands in for the payment: the reminder only looks at confirmed orders.</summary>
    private static async Task ConfirmAsync(MySqlConnectionFactory connections, string bookingId)
    {
        await using var connection = await connections.OpenAsync(CancellationToken.None);
        await using var command = new MySqlCommand(
            "UPDATE booking_items SET status = 'confirmed' WHERE booking_id = @id", connection);
        command.Parameters.AddWithValue("@id", bookingId);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<DateTime?> SentAtAsync(MySqlConnectionFactory connections, string bookingId)
    {
        await using var connection = await connections.OpenAsync(CancellationToken.None);
        await using var command = new MySqlCommand(
            "SELECT reminder_sent_at FROM booking_items WHERE booking_id = @id", connection);
        command.Parameters.AddWithValue("@id", bookingId);
        return await command.ExecuteScalarAsync() is DateTime at ? at : null;
    }

    private sealed class FakeSender(bool succeed) : IEmailSender
    {
        private readonly ConcurrentBag<EmailMessage> sent = [];

        public int SentFor(string bookingCode) => sent.Count(m => m.TextBody.Contains(bookingCode));

        public Task<bool> SendAsync(EmailMessage message, CancellationToken ct)
        {
            sent.Add(message);
            return Task.FromResult(succeed);
        }
    }
}
