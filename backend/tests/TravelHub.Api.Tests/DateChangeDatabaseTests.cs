using System.Globalization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MySqlConnector;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Configuration;
using TravelHub.Api.Data;
using TravelHub.Api.Features.Admin;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Admin.Bookings;
using TravelHub.Api.Features.Auth;
using TravelHub.Api.Features.Admin.CheckIn;
using TravelHub.Api.Features.Admin.Departures;
using TravelHub.Api.Features.Bookings;
using TravelHub.Api.Features.Tickets;
using static TravelHub.Api.Tests.LocalTestDatabase;

namespace TravelHub.Api.Tests;

/// <summary>
/// "Đổi ngày khởi hành" on real rows. Each test copies a real departure into temporary departures of the same tour
/// (same fares unless said otherwise), books paid orders on them, and deletes everything afterwards (orders,
/// changes, audit rows, the temporary departures). Real database, opt-in (see <see cref="LocalTestDatabase"/>).
/// </summary>
[Collection(LocalTestDatabase.Collection)]
public sealed class DateChangeDatabaseTests
{
    private sealed class Scope(MySqlConnectionFactory connections, ulong customerId, ulong template, ulong adminId)
    {
        public MySqlConnectionFactory Connections { get; } = connections;
        public List<ulong> Departures { get; } = [];
        public List<string> Bookings { get; } = [];
        public ulong CustomerId { get; } = customerId;
        public ulong Template { get; } = template;
        public ulong AdminId { get; } = adminId;
        public Account Admin { get; } = new(new AuthUserDto(adminId.ToString(CultureInfo.InvariantCulture),
            "Quản trị", "quantri@saihanh.example", null,
            [new RoleAssignmentDto(RoleCodes.Admin, RoleScopes.Global, null, null)]), "hash", null,
            AccountStatus.Active);
    }

    [DatabaseFact]
    public async Task Moving_an_order_moves_its_seats_and_opposite_moves_do_not_drift()
    {
        var scope = await ScopeAsync();
        try
        {
            var (a, b) = (await DepartureAsync(scope, 20), await DepartureAsync(scope, 20));
            var x = await PaidOrderAsync(scope, a, adults: 2);
            var service = Service(scope.Connections);
            var options = await service.OptionsAsync(scope.Admin, x, CancellationToken.None);
            Assert.True(options.Single(o => o.DepartureId == Id(b)).Allowed);

            await service.ChangeAsync(scope.Admin, x, new DateChangeRequest(Id(b), 0, 0, "Khách xin đổi"),
                CancellationToken.None);
            Assert.Equal((0, 2), (await SeatsAsync(scope, a), await SeatsAsync(scope, b)));

            var y = await PaidOrderAsync(scope, a, adults: 2);
            await Task.WhenAll(
                service.ChangeAsync(scope.Admin, x, new DateChangeRequest(Id(a), 0, 0, null), CancellationToken.None),
                service.ChangeAsync(scope.Admin, y, new DateChangeRequest(Id(b), 0, 0, null), CancellationToken.None));
            Assert.Equal((2, 2), (await SeatsAsync(scope, a), await SeatsAsync(scope, b)));
        }
        finally
        {
            await CleanupAsync(scope);
        }
    }

    [DatabaseFact]
    public async Task An_issued_ticket_gets_a_new_version_and_its_old_qr_is_refused_at_check_in()
    {
        var scope = await ScopeAsync();
        try
        {
            var a = await DepartureAsync(scope, 20);
            // Leaving tomorrow and guaranteed: check-in is open there, so the scan below fails only on the version.
            var tomorrow = await DepartureAsync(scope, 20, daysAhead: 1, status: "guaranteed");
            var x = await PaidOrderAsync(scope, a, adults: 1);
            var itemId = await ScalarAsync(scope, $"SELECT id FROM booking_items WHERE booking_id = {x}");
            var ticket = await new TicketRepository(scope.Connections).EnsureTicketAsync(itemId,
                CancellationToken.None);
            var oldQr = TicketToken.Sign(ticket.Code, ticket.Version, SigningKey);

            await Service(scope.Connections).ChangeAsync(scope.Admin, x,
                new DateChangeRequest(Id(tomorrow), 0, 0, null), CancellationToken.None);

            var version = await ScalarAsync(scope,
                $"SELECT version FROM tour_tickets WHERE booking_item_id = {itemId}");
            Assert.Equal((ulong)ticket.Version + 1, version);
            var checkIn = CheckIn(scope.Connections);
            var refused = await Assert.ThrowsAsync<ApiException>(() => checkIn.ScanAsync(scope.Admin, Id(tomorrow),
                new ScanTicketRequest(oldQr), CancellationToken.None));
            Assert.Equal(409, refused.StatusCode);
            Assert.Contains("cấp lại", refused.Message);
            var newQr = TicketToken.Sign(ticket.Code, (int)version, SigningKey);
            Assert.Equal(x, (await checkIn.ScanAsync(scope.Admin, Id(tomorrow), new ScanTicketRequest(newQr),
                CancellationToken.None)).BookingId);
        }
        finally
        {
            await CleanupAsync(scope);
        }
    }

    [DatabaseFact]
    public async Task An_order_without_a_ticket_changes_date_and_gets_none()
    {
        var scope = await ScopeAsync();
        try
        {
            var (a, b) = (await DepartureAsync(scope, 20), await DepartureAsync(scope, 20));
            var x = await PaidOrderAsync(scope, a, adults: 1);

            await Service(scope.Connections).ChangeAsync(scope.Admin, x, new DateChangeRequest(Id(b), 0, 0, null),
                CancellationToken.None);

            Assert.Equal(0UL, await ScalarAsync(scope, "SELECT COUNT(*) FROM tour_tickets t JOIN booking_items i"
                + $" ON i.id = t.booking_item_id WHERE i.booking_id = {x}"));
            Assert.Equal((0, 1), (await SeatsAsync(scope, a), await SeatsAsync(scope, b)));
        }
        finally
        {
            await CleanupAsync(scope);
        }
    }

    private const string SigningKey = "test-signing-key-for-date-change-0123456789";

    private static CheckInService CheckIn(MySqlConnectionFactory connections) => new(
        new AdminAccessService(new OrganizationRepository(connections)), new AdminDepartureRepository(connections),
        new CheckInRepository(connections), Clock, Options.Create(new TicketOptions { SigningKey = SigningKey }));

    /// <summary>
    /// Partial cancellation and date change on the same order at once, both taking departures before the order:
    /// whichever commits first changes the other's quote (the cancellation fee tier moves with the departure date,
    /// the date-change refund moves with the party), so exactly one succeeds and the other gets 409, never a
    /// deadlock error; seats add up.
    /// </summary>
    [DatabaseFact]
    public async Task Partial_cancel_and_date_change_together_lock_in_the_same_order()
    {
        var scope = await ScopeAsync();
        try
        {
            var a = await DepartureAsync(scope, 20, daysAhead: 20);
            var b = await DepartureAsync(scope, 20, daysAhead: 10);
            var x = await PaidOrderAsync(scope, a, adults: 2, children: 1);
            var (repository, _, emails) = Services(scope.Connections);
            var options = Options.Create(new BookingOptions());
            var access = new AdminAccessService(new OrganizationRepository(scope.Connections));
            var staff = new AdminBookingService(repository, access, Clock, options, emails,
                NullLogger<AdminBookingService>.Instance);
            var partial = new PartialCancellationService(access, repository, staff, Clock, options, emails,
                NullLogger<PartialCancellationService>.Instance);
            var child = (await staff.GetAsync(scope.Admin, x, CancellationToken.None)).Passengers
                .Single(p => p.PassengerType == PassengerType.Child).Id!;
            var quote = await partial.QuoteAsync(scope.Admin, x, child, CancellationToken.None);

            var outcomes = await Task.WhenAll(
                Outcome(() => partial.CancelAsync(scope.Admin, x, new PartialCancelRequest([child],
                    quote.PolicyRefund, quote.PolicyRefund, "Bé không đi được"), CancellationToken.None)),
                Outcome(() => Service(scope.Connections).ChangeAsync(scope.Admin, x,
                    new DateChangeRequest(Id(b), 0, 0, null), CancellationToken.None)));

            Assert.DoesNotContain(DeadlockOutcome, outcomes);
            Assert.Equal(1, outcomes.Count(o => o == 200));
            Assert.Equal(1, outcomes.Count(o => o == 409));
            var seats = (await SeatsAsync(scope, a), await SeatsAsync(scope, b));
            Assert.True(seats is (2, 0) or (0, 3), $"Seats A/B = {seats}");
        }
        finally
        {
            await CleanupAsync(scope);
        }
    }

    [DatabaseFact]
    public async Task A_cheaper_date_refunds_the_difference_then_a_cancellation_refunds_by_the_new_value()
    {
        var scope = await ScopeAsync();
        try
        {
            // 10tr paid in full (2 adults × 5tr), moved to an 8tr date (2 × 4tr) 20+ days ahead: fee 0%, 2tr back.
            var (a, b) = (await DepartureAsync(scope, 20, daysAhead: 20), await DepartureAsync(scope, 20, daysAhead: 25));
            await ExecuteAsync(scope, $"UPDATE tour_departures SET adult_price = 5000000 WHERE id = {a}");
            await ExecuteAsync(scope, $"UPDATE tour_departures SET adult_price = 4000000 WHERE id = {b}");
            var x = await PaidOrderAsync(scope, a, adults: 2);
            await Service(scope.Connections).ChangeAsync(scope.Admin, x, new DateChangeRequest(Id(b), 2_000_000m,
                2_000_000m, null), CancellationToken.None);
            Assert.Equal(2_000_000UL, await ScalarAsync(scope, "SELECT COALESCE(SUM(r.amount), 0) FROM refunds r"
                + $" JOIN payments p ON p.id = r.payment_id WHERE p.booking_id = {x}"));

            // Then the customer cancels 20+ days before the new date: fee 10% × 8tr = 800k, 7,2tr back.
            var (_, bookings, _) = Services(scope.Connections);
            var quote = (await bookings.GetForCustomerAsync(scope.CustomerId, x, CancellationToken.None))
                .CancellationQuote!;
            Assert.Equal((800_000m, 7_200_000m), (quote.Fee, quote.RefundAmount));
            await bookings.CancelForCustomerAsync(scope.CustomerId, x, new CancelBookingRequest(quote.RefundAmount),
                CancellationToken.None);

            var refunded = await ScalarAsync(scope, "SELECT COALESCE(SUM(r.amount), 0) FROM refunds r"
                + $" JOIN payments p ON p.id = r.payment_id WHERE p.booking_id = {x}");
            Assert.Equal(9_200_000UL, refunded); // ≤ 10tr collected: 800k kept, the fee on the value left
        }
        finally
        {
            await CleanupAsync(scope);
        }
    }

    /// <summary>200 on success, the API status on a refusal; any other failure (a deadlock error) propagates.</summary>
    private static async Task<int> Outcome(Func<Task> action)
    {
        try
        {
            await action();
            return 200;
        }
        catch (ApiException error) when (error.Message.Contains("vui lòng thử lại"))
        {
            // The services turn a MySQL deadlock (1213) into this message: it means the locks met in opposite order.
            return DeadlockOutcome;
        }
        catch (ApiException error)
        {
            return error.StatusCode;
        }
    }

    private const int DeadlockOutcome = 1213;

    [DatabaseFact]
    public async Task Two_orders_racing_for_the_last_seat_make_one_change()
    {
        var scope = await ScopeAsync();
        try
        {
            var (a, b, last) = (await DepartureAsync(scope, 20), await DepartureAsync(scope, 20),
                await DepartureAsync(scope, 1));
            var x = await PaidOrderAsync(scope, a, adults: 1);
            var y = await PaidOrderAsync(scope, b, adults: 1);
            var service = Service(scope.Connections);
            var results = await Task.WhenAll(TryAsync(x), TryAsync(y));
            Assert.Equal(1, results.Count(ok => ok));
            Assert.Equal(1, await SeatsAsync(scope, last));
            Assert.Equal(1, await SeatsAsync(scope, a) + await SeatsAsync(scope, b));

            async Task<bool> TryAsync(string order)
            {
                try
                {
                    await service.ChangeAsync(scope.Admin, order, new DateChangeRequest(Id(last), 0, 0, null),
                        CancellationToken.None);
                    return true;
                }
                catch (ApiException) { return false; }
            }
        }
        finally
        {
            await CleanupAsync(scope);
        }
    }

    [DatabaseFact]
    public async Task Checked_in_late_and_more_expensive_changes_are_refused()
    {
        var scope = await ScopeAsync();
        try
        {
            var (a, b) = (await DepartureAsync(scope, 20), await DepartureAsync(scope, 20));
            var dearer = await DepartureAsync(scope, 20, priceIncrease: 1_000_000m);
            var soon = await DepartureAsync(scope, 20, daysAhead: 5);
            var service = Service(scope.Connections);
            var x = await PaidOrderAsync(scope, a, adults: 1);
            Assert.Equal(409, await StatusAsync(() => service.ChangeAsync(scope.Admin, x,
                new DateChangeRequest(Id(dearer), 0, 0, null), CancellationToken.None)));

            await ExecuteAsync(scope, "INSERT INTO passenger_check_ins (passenger_id, booking_item_id, checked_in_by)"
                + $" SELECT p.id, p.booking_item_id, {scope.AdminId} FROM booking_passengers p JOIN booking_items i"
                + $" ON i.id = p.booking_item_id WHERE i.booking_id = {x}");
            Assert.Equal(409, await StatusAsync(() => service.ChangeAsync(scope.Admin, x,
                new DateChangeRequest(Id(b), 0, 0, null), CancellationToken.None)));

            var late = await PaidOrderAsync(scope, soon, adults: 1);
            Assert.Equal(409, await StatusAsync(() => service.ChangeAsync(scope.Admin, late,
                new DateChangeRequest(Id(b), 0, 0, null), CancellationToken.None)));
        }
        finally
        {
            await CleanupAsync(scope);
        }
    }

    private static DateChangeService Service(MySqlConnectionFactory connections)
    {
        var (repository, _, emails) = Services(connections);
        var options = Options.Create(new BookingOptions());
        var access = new AdminAccessService(new OrganizationRepository(connections));
        var staff = new AdminBookingService(repository, access, Clock, options, emails,
            NullLogger<AdminBookingService>.Instance);
        return new DateChangeService(access, repository, staff, Clock, options, emails,
            NullLogger<DateChangeService>.Instance);
    }

    private static async Task<Scope> ScopeAsync()
    {
        var connections = Connections();
        var (customerId, template) = await FixturesAsync(connections);
        var scope = new Scope(connections, customerId, ulong.Parse(template, CultureInfo.InvariantCulture), 0);
        var adminId = await ScalarAsync(scope, "SELECT id FROM users WHERE email = 'quantri@saihanh.example'");
        return new Scope(connections, customerId, scope.Template, adminId);
    }

    /// <summary>
    /// A temporary copy of the template departure: the first free day from <paramref name="daysAhead"/> days ahead
    /// (searching up to 6 days, so a "soon" one stays under 7 days), or after the tour's last departure; open, sold
    /// until the day before (sales_close_days 0), with <paramref name="capacity"/> seats.
    /// </summary>
    private static async Task<ulong> DepartureAsync(Scope scope, int capacity, decimal priceIncrease = 0,
        int? daysAhead = null, string status = "open")
    {
        await using var connection = await scope.Connections.OpenAsync(CancellationToken.None);
        var date = daysAhead is { } days ? $"'{await FreeDayAsync(connection, scope.Template, days):yyyy-MM-dd}'"
            : "(SELECT MAX(x.departure_date) + INTERVAL 1 DAY FROM tour_departures x WHERE x.tour_id = t.tour_id)";
        await using var command = new MySqlCommand($"""
            INSERT INTO tour_departures (tour_id, operating_branch_id, departure_location_id, departure_date,
                return_date, capacity, min_guests, reserved_seats, adult_price, child_price, infant_price,
                is_non_refundable, status, sales_close_days)
            SELECT t.tour_id, t.operating_branch_id, t.departure_location_id, {date},
                {date} + INTERVAL DATEDIFF(t.return_date, t.departure_date) DAY, {capacity}, 1, 0,
                t.adult_price + {priceIncrease.ToString(CultureInfo.InvariantCulture)}, NULL, NULL, 0, '{status}', 0
            FROM (SELECT * FROM tour_departures WHERE id = {scope.Template}) t
            """, connection);
        await command.ExecuteNonQueryAsync();
        var id = (ulong)command.LastInsertedId;
        scope.Departures.Add(id);
        return id;
    }

    private static async Task<DateOnly> FreeDayAsync(MySqlConnection connection, ulong template, int fromDays)
    {
        // A "soon" departure must stay under a week ahead; a later one may move a few days to find a free date.
        for (var day = fromDays; day <= (fromDays < 7 ? 6 : fromDays + 10); day++)
        {
            var date = Clock.Today.AddDays(day);
            await using var taken = new MySqlCommand("""
                SELECT COUNT(*) FROM tour_departures x JOIN tour_departures t ON t.id = @template
                WHERE x.tour_id = t.tour_id AND x.departure_location_id = t.departure_location_id
                    AND x.departure_date = @date
                """, connection);
            taken.Parameters.AddWithValue("@template", template);
            taken.Parameters.AddWithValue("@date", date);
            if (Convert.ToInt32(await taken.ExecuteScalarAsync()) == 0) return date;
        }
        throw new InvalidOperationException("No free day under a week ahead for the temporary departure.");
    }

    private static async Task<string> PaidOrderAsync(Scope scope, ulong departure, int adults, int children = 0)
    {
        var (_, bookings, _) = Services(scope.Connections);
        var passengers = Enumerable.Range(1, adults)
            .Select(i => new PassengerInput($"Khách Đổi Ngày {(char)('A' + i)}", PassengerType.Adult, null))
            .Concat(Enumerable.Range(1, children)
                .Select(i => new PassengerInput($"Bé Đổi Ngày {(char)('A' + i)}", PassengerType.Child, null)))
            .ToList();
        BookingDetailDto booking;
        try
        {
            booking = await bookings.CreateTourAsync(scope.CustomerId,
                new CreateTourBookingRequest(Id(departure), adults, children, passengers), CancellationToken.None);
        }
        catch (ApiValidationException error)
        {
            // Name the fields, so a fixture problem says what the server refused.
            throw new InvalidOperationException(string.Join("; ", error.Errors.Select(e =>
                $"{e.Key}: {string.Join(", ", e.Value)}")), error);
        }
        scope.Bookings.Add(booking.Id);
        await ExecuteAsync(scope, $"""
            INSERT INTO payments (booking_id, provider, amount, status, paid_at)
            VALUES ({booking.Id}, 'vnpay', {booking.Total.ToString(CultureInfo.InvariantCulture)}, 'succeeded',
                UTC_TIMESTAMP(6));
            UPDATE booking_items SET status = 'confirmed' WHERE booking_id = {booking.Id};
            """);
        return booking.Id;
    }

    /// <summary>
    /// Removes every order and temporary departure the test made, even after a failure halfway: each order is
    /// cleaned on its own, and the first error is raised only once everything else was tried.
    /// </summary>
    private static async Task CleanupAsync(Scope scope)
    {
        var errors = new List<Exception>();
        foreach (var booking in scope.Bookings)
        {
            try
            {
                await CleanupOrderAsync(scope, booking);
            }
            catch (Exception error)
            {
                errors.Add(error);
            }
        }
        if (scope.Departures.Count > 0)
            await ExecuteAsync(scope,
                $"DELETE FROM tour_departures WHERE id IN ({string.Join(", ", scope.Departures)})");
        if (errors.Count > 0) throw new AggregateException(errors);
    }

    private static async Task CleanupOrderAsync(Scope scope, string booking)
    {
        {
            // Every audit row of a test order is the test's own (date change, partial cancel, ...).
            await ExecuteAsync(scope, "DELETE FROM audit_logs WHERE entity_type = 'booking'"
                + $" AND entity_id = '{booking}'");
            await ExecuteAsync(scope, $"DELETE FROM booking_changes WHERE booking_id = {booking}");
            await ExecuteAsync(scope, "DELETE c FROM passenger_check_ins c JOIN booking_items i ON"
                + $" i.id = c.booking_item_id WHERE i.booking_id = {booking}");
            var departure = await ScalarAsync(scope, "SELECT td.tour_departure_id FROM tour_booking_details td JOIN"
                + $" booking_items i ON i.id = td.booking_item_id WHERE i.booking_id = {booking}");
            // A cancelled order already gave its seats back: only a live one still holds them.
            var seats = await ScalarAsync(scope, "SELECT IF(i.status IN ('pending', 'confirmed'), td.adult_count"
                + " + td.child_count, 0) FROM tour_booking_details td"
                + $" JOIN booking_items i ON i.id = td.booking_item_id WHERE i.booking_id = {booking}");
            await DeleteBookingAsync(scope.Connections, booking, Id(departure), (int)seats);
        }
    }

    private static async Task<int> StatusAsync(Func<Task> action) =>
        (await Assert.ThrowsAnyAsync<ApiException>(action)).StatusCode;

    private static async Task<int> SeatsAsync(Scope scope, ulong departure) =>
        (int)await ScalarAsync(scope, $"SELECT reserved_seats FROM tour_departures WHERE id = {departure}");

    private static string Id(ulong id) => id.ToString(CultureInfo.InvariantCulture);

    private static async Task<ulong> ScalarAsync(Scope scope, string sql, bool allowNone = false)
    {
        await using var connection = await scope.Connections.OpenAsync(CancellationToken.None);
        await using var command = new MySqlCommand(sql, connection);
        var value = await command.ExecuteScalarAsync();
        if (value is null or DBNull)
            return allowNone ? 0UL : throw new InvalidOperationException("Needs the demo seed: " + sql);
        return Convert.ToUInt64(value);
    }

    private static async Task ExecuteAsync(Scope scope, string sql)
    {
        await using var connection = await scope.Connections.OpenAsync(CancellationToken.None);
        await using var command = new MySqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
