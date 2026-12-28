using System.Globalization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MySqlConnector;
using TravelHub.Api.Common.Email;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Configuration;
using TravelHub.Api.Data;
using TravelHub.Api.Features.Admin;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Admin.Bookings;
using TravelHub.Api.Features.Auth;
using TravelHub.Api.Features.Bookings;
using TravelHub.Api.Features.Payments;
using TravelHub.Api.Features.RevenueManagement;
using static TravelHub.Api.Tests.LocalTestDatabase;

namespace TravelHub.Api.Tests;

/// <summary>
/// Selling by fare class on the real database (RevenueManagement:FareClassesEnabled = true): the cheapest class
/// under the nested limit, a group moved up, two orders racing for the last cheap seat, the 409 with the new price,
/// deposit and cancellation fee on the class price, a date change priced at the new departure's cheapest open class
/// (6c), and the plan leaving departures past their cut-off alone. Works
/// on departures it creates (copies of a template) and deletes them with every order. Opt-in
/// (<see cref="LocalTestDatabase"/>).
/// </summary>
[Collection(LocalTestDatabase.Collection)]
public sealed class FareClassDatabaseTests
{
    private const int Capacity = 10;
    private static readonly BookingOptions Settings = new() { SimulatedPaymentEnabled = true };
    private static readonly RevenueManagementOptions On = new() { FareClassesEnabled = true };

    [DatabaseFact]
    public async Task The_cheapest_class_under_the_nested_limit_wins_and_a_group_moves_up()
    {
        await using var scope = await Scope.OpenAsync(On);
        var departure = await scope.DepartureAsync(saverProtection: 3, superProtection: 6);

        var pair = await scope.BookAsync(departure, adults: 2);
        Assert.Equal(2 * FareClassRules.Price(scope.AdultPrice, 0.70m), pair.Total);
        Assert.Equal("super_saver", await scope.FareClassOfAsync(pair.Id));
        Assert.Equal("Siêu tiết kiệm", (await scope.Bookings.GetForCustomerAsync(scope.Customer, pair.Id,
            CancellationToken.None)).FareClassName);
        // 8 seats left, 6 kept for the dearer classes: 4 guests no longer fit the cheapest class.
        var group = await scope.BookAsync(departure, adults: 4);
        Assert.Equal(4 * FareClassRules.Price(scope.AdultPrice, 0.85m), group.Total);
        Assert.Equal("saver", await scope.FareClassOfAsync(group.Id));
    }

    [DatabaseFact]
    public async Task Two_orders_racing_for_the_last_cheap_seat_never_pass_the_limit()
    {
        await using var scope = await Scope.OpenAsync(On);
        var departure = await scope.DepartureAsync(saverProtection: 0, superProtection: Capacity - 1);
        var attempts = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => scope.TryBookAsync(departure, 1,
            "super_saver")));

        Assert.Single(attempts, a => a.Booking is not null);
        var refused = Assert.Single(attempts, a => a.Error is not null).Error!;
        Assert.Equal((409, TourFares.ChangedCode), (refused.StatusCode, refused.Code));
        Assert.Equal(1L, await scope.ScalarAsync("SELECT reserved_seats FROM tour_departures WHERE id = @id",
            departure));
    }

    [DatabaseFact]
    public async Task A_class_closed_meanwhile_answers_409_with_the_new_price_and_holds_nothing()
    {
        await using var scope = await Scope.OpenAsync(On);
        var departure = await scope.DepartureAsync(saverProtection: 0, superProtection: Capacity);
        var quote = await scope.Bookings.QuoteTourAsync(scope.Customer, new TourQuoteRequest(departure, 1, 0),
            CancellationToken.None);
        Assert.Equal("saver", quote.Fare!.Code);

        var error = (await scope.TryBookAsync(departure, 1, "super_saver")).Error!;
        Assert.Equal(409, error.StatusCode);
        Assert.Equal("saver", error.Extensions!["fareClass"]);
        Assert.Equal(FareClassRules.Price(scope.AdultPrice, 0.85m), error.Extensions["adultPrice"]);
        Assert.Equal(0L, await scope.ScalarAsync("SELECT reserved_seats FROM tour_departures WHERE id = @id",
            departure));
    }

    [DatabaseFact]
    public async Task Deposit_and_cancellation_fee_are_taken_on_the_class_price()
    {
        await using var scope = await Scope.OpenAsync(On);
        var departure = await scope.DepartureAsync(saverProtection: 0, superProtection: 0);
        var classTotal = 2 * FareClassRules.Price(scope.AdultPrice, 0.70m);

        var deposit = await scope.BookAsync(departure, adults: 2, PaymentPlan.Deposit);
        Assert.Equal(classTotal, deposit.Total);
        Assert.Equal(DepositRules.Amount(classTotal, Settings.Deposit), deposit.AmountDueNow);

        var full = await scope.BookAsync(departure, adults: 2);
        await scope.Payments.PayAsync(scope.Customer, full.Id, new PayBookingRequest(null, null),
            CancellationToken.None);
        var detail = await scope.Bookings.GetForCustomerAsync(scope.Customer, full.Id, CancellationToken.None);
        var expected = CancellationPolicy.Quote(classTotal, classTotal, detail.StartDate!.Value, Clock.Today, false,
            Settings.EffectiveCancellationTiers);
        Assert.Equal((expected.Fee, expected.RefundAmount),
            (detail.CancellationQuote!.Fee, detail.CancellationQuote.RefundAmount));
    }

    [DatabaseFact]
    public async Task With_classes_off_the_order_keeps_the_single_standard_fare()
    {
        await using var scope = await Scope.OpenAsync(new RevenueManagementOptions());
        var departure = await scope.DepartureAsync(saverProtection: 0, superProtection: 0);
        var order = await scope.BookAsync(departure, adults: 2);
        Assert.Equal(2 * scope.AdultPrice, order.Total);
        Assert.Equal(FareClassCodes.Standard, await scope.FareClassOfAsync(order.Id));
        Assert.Equal("Tiêu chuẩn", order.FareClassName);
    }

    [DatabaseFact]
    public async Task The_plan_leaves_departures_past_their_sales_cut_off_alone()
    {
        await using var scope = await Scope.OpenAsync(On);
        var onSale = await scope.DepartureAsync(saverProtection: 0, superProtection: 0);
        // Leaves in 20 days but stopped selling 25 days before: past its cut-off.
        var closed = await scope.DepartureAsync(saverProtection: 2, superProtection: 4, salesCloseDays: 25,
            fromDay: 20);
        var inputs = await new FareClassRepository(scope.Connections).PlanInputsAsync(Clock.Today,
            CancellationToken.None);
        var ids = inputs.Select(i => i.DepartureId.ToString(CultureInfo.InvariantCulture)).ToList();
        Assert.Contains(onSale, ids);
        Assert.DoesNotContain(closed, ids);
    }

    [DatabaseFact]
    public async Task A_date_change_takes_the_cheapest_open_class_and_refunds_on_its_price()
    {
        await using var scope = await Scope.OpenAsync(On);
        var from = await scope.DepartureAsync(0, 0, withClasses: false);
        var order = await scope.PaidAsync(from);
        Assert.Equal(2 * scope.AdultPrice, order.Total);
        var to = await scope.DepartureAsync(saverProtection: 0, superProtection: 0);

        var option = (await scope.DateChanges().OptionsAsync(scope.Admin, order.Id, CancellationToken.None))
            .Single(o => o.DepartureId == to);
        var classPrice = 2 * FareClassRules.Price(scope.AdultPrice, 0.70m);
        var expected = DateChangeRules.Evaluate(new DateChangeParty(2, 0, 0, order.Total, 0),
            new DateChangeFares(classPrice / 2, null, null), order.Total, option.FeePercent);
        Assert.True(option.Allowed);
        Assert.Equal((classPrice, expected.Refund), (option.NewPrice, option.Refund));

        Assert.Equal("Tiêu chuẩn", order.FareClassName);
        // The staff view of the moved order names its new class.
        var moved = await scope.DateChanges().ChangeAsync(scope.Admin, order.Id,
            new DateChangeRequest(to, option.Refund, null, "Đổi sang lịch có hạng giá"), CancellationToken.None);
        Assert.Equal("Siêu tiết kiệm", moved.FareClassName);
        Assert.Equal("super_saver", await scope.FareClassOfAsync(order.Id));
        Assert.Equal((long)option.Refund, await scope.ScalarAsync("SELECT COALESCE(SUM(r.amount), 0) FROM refunds r"
            + " JOIN payments p ON p.id = r.payment_id WHERE p.booking_id = @id", order.Id));
    }

    [DatabaseFact]
    public async Task A_date_change_to_a_dearer_class_is_refused()
    {
        await using var scope = await Scope.OpenAsync(On);
        var order = await scope.PaidAsync(await scope.DepartureAsync(saverProtection: 0, superProtection: 0));
        Assert.Equal(2 * FareClassRules.Price(scope.AdultPrice, 0.70m), order.Total);
        // Both cheaper classes closed by their limits: only the standard fare is open there, dearer than paid.
        var to = await scope.DepartureAsync(saverProtection: Capacity, superProtection: Capacity);

        var option = (await scope.DateChanges().OptionsAsync(scope.Admin, order.Id, CancellationToken.None))
            .Single(o => o.DepartureId == to);
        Assert.False(option.Allowed);
        Assert.Equal(DateChangeRules.MoreExpensive, option.Refusal);
        Assert.Equal(2 * scope.AdultPrice, option.NewPrice);
        var error = await Assert.ThrowsAsync<ApiException>(() => scope.DateChanges().ChangeAsync(scope.Admin,
            order.Id, new DateChangeRequest(to, 0, null, null), CancellationToken.None));
        Assert.Equal(409, error.StatusCode);
    }

    private sealed record Attempt(BookingDetailDto? Booking, ApiException? Error);

    /// <summary>Services with the given fare-class settings, the demo customer, and cleanup of every order and
    /// departure made through it.</summary>
    private sealed class Scope : IAsyncDisposable
    {
        private readonly List<(string Booking, string Departure)> orders = [];
        private readonly List<string> departures = [];
        private ulong template;
        private ulong auditBefore;

        public required MySqlConnectionFactory Connections { get; init; }
        public required BookingService Bookings { get; init; }
        public required BookingPaymentService Payments { get; init; }
        public required BookingRepository Repository { get; init; }
        public required BookingEmailNotifier Emails { get; init; }
        public required RevenueManagementOptions Revenue { get; init; }
        public ulong Customer { get; private set; }
        public ulong AdminId { get; private set; }

        public Account Admin => new(new AuthUserDto(AdminId.ToString(CultureInfo.InvariantCulture), "Quản trị",
            "quantri@saihanh.example", null, [new RoleAssignmentDto(RoleCodes.Admin, RoleScopes.Global, null, null)]),
            "hash", null, AccountStatus.Active);

        public DateChangeService DateChanges()
        {
            var access = new AdminAccessService(new OrganizationRepository(Connections));
            var options = Options.Create(Settings);
            var staff = new AdminBookingService(Repository, access, Clock, options, Emails,
                NullLogger<AdminBookingService>.Instance);
            return new DateChangeService(access, Repository, staff, Clock, options, Emails,
                NullLogger<DateChangeService>.Instance, Options.Create(Revenue));
        }

        /// <summary>A two-adult order on <paramref name="departure"/>, paid in full (simulated payment).</summary>
        public async Task<BookingDetailDto> PaidAsync(string departure)
        {
            var order = await BookAsync(departure, adults: 2);
            await Payments.PayAsync(Customer, order.Id, new PayBookingRequest(null, null), CancellationToken.None);
            return order;
        }
        public decimal AdultPrice { get; private set; }

        public static async Task<Scope> OpenAsync(RevenueManagementOptions revenue)
        {
            var connections = Connections();
            var repository = new BookingRepository(connections);
            var options = Options.Create(Settings);
            var emails = new BookingEmailNotifier(repository, new NoMail(), Options.Create(new EmailOptions()),
                NullLogger<BookingEmailNotifier>.Instance);
            var bookings = new BookingService(repository, Clock, options, Options.Create(new SePayOptions()), emails,
                NullLogger<BookingService>.Instance, Options.Create(revenue));
            var payments = new BookingPaymentService(repository, bookings, Clock,
                NullLogger<BookingPaymentService>.Instance, new VnPayPaymentGateway(Options.Create(new VnPayOptions())),
                new SePayPaymentGateway(Options.Create(new SePayOptions())),
                new SePayOrderClient(new HttpClient(), Options.Create(new SePayOptions()),
                    NullLogger<SePayOrderClient>.Instance), emails, options);
            var scope = new Scope { Connections = connections, Bookings = bookings, Payments = payments,
                Repository = repository, Emails = emails, Revenue = revenue };
            scope.Customer = (await FixturesAsync(connections)).Customer;
            scope.AdminId = (ulong)await scope.ScalarAsync(
                "SELECT id FROM users WHERE email = 'quantri@saihanh.example'", "0");
            scope.auditBefore = (ulong)await scope.ScalarAsync("SELECT COALESCE(MAX(id), 0) FROM audit_logs", "0");
            scope.template = (ulong)await scope.ScalarAsync("""
                SELECT d.id FROM tour_departures d JOIN tours t ON t.id = d.tour_id AND t.status = 'published'
                WHERE d.status = 'open' AND d.is_non_refundable = 0 ORDER BY d.id LIMIT 1
                """, "0");
            scope.AdultPrice = Convert.ToDecimal(await scope.ScalarValueAsync(
                "SELECT adult_price FROM tour_departures WHERE id = @id",
                scope.template.ToString(CultureInfo.InvariantCulture)));
            return scope;
        }

        /// <summary>A copy of the template <paramref name="fromDay"/>+ days ahead with 10 seats, no child fare, and
        /// the three default classes with the given protection levels.</summary>
        public async Task<string> DepartureAsync(int saverProtection, int superProtection, int salesCloseDays = 0,
            int fromDay = 40, bool withClasses = true)
        {
            await using var connection = await Connections.OpenAsync(CancellationToken.None);
            var date = await FreeDayAsync(connection, fromDay);
            await using var insert = new MySqlCommand("""
                INSERT INTO tour_departures (tour_id, operating_branch_id, departure_location_id, departure_date,
                    return_date, capacity, min_guests, reserved_seats, adult_price, child_price, infant_price,
                    is_non_refundable, status, sales_close_days)
                SELECT t.tour_id, t.operating_branch_id, t.departure_location_id, @date,
                    @date + INTERVAL DATEDIFF(t.return_date, t.departure_date) DAY, @capacity, 1, 0, t.adult_price,
                    NULL, NULL, 0, 'open', @close
                FROM tour_departures t WHERE t.id = @template
                """, connection);
            insert.Parameters.AddWithValue("@date", date);
            insert.Parameters.AddWithValue("@capacity", Capacity);
            insert.Parameters.AddWithValue("@close", salesCloseDays);
            insert.Parameters.AddWithValue("@template", template);
            await insert.ExecuteNonQueryAsync();
            var id = (ulong)insert.LastInsertedId;
            departures.Add(id.ToString(CultureInfo.InvariantCulture));
            if (!withClasses) return departures[^1];
            await using var classes = new MySqlCommand("""
                INSERT INTO departure_fare_classes (departure_id, fare_class, class_rank, price_ratio, sales_until_days,
                    protection_level)
                VALUES (@id, 'standard', 0, 1, NULL, 0), (@id, 'saver', 1, 0.85, 14, @saver),
                    (@id, 'super_saver', 2, 0.70, 30, @super)
                """, connection);
            classes.Parameters.AddWithValue("@id", id);
            classes.Parameters.AddWithValue("@saver", saverProtection);
            classes.Parameters.AddWithValue("@super", superProtection);
            await classes.ExecuteNonQueryAsync();
            return departures[^1];
        }

        public async Task<BookingDetailDto> BookAsync(string departure, int adults, string plan = PaymentPlan.Full)
        {
            var order = await Bookings.CreateTourAsync(Customer, Request(departure, adults, plan, null),
                CancellationToken.None);
            lock (orders) orders.Add((order.Id, departure));
            return order;
        }

        public async Task<Attempt> TryBookAsync(string departure, int adults, string expectedClass)
        {
            try
            {
                var order = await Bookings.CreateTourAsync(Customer,
                    Request(departure, adults, PaymentPlan.Full, expectedClass), CancellationToken.None);
                lock (orders) orders.Add((order.Id, departure));
                return new Attempt(order, null);
            }
            catch (ApiException error)
            {
                return new Attempt(null, error);
            }
        }

        public async Task<string> FareClassOfAsync(string bookingId) =>
            Convert.ToString(await ScalarValueAsync("SELECT fare_class FROM bookings WHERE id = @id", bookingId),
                CultureInfo.InvariantCulture)!;

        public async Task<long> ScalarAsync(string sql, string id) => Convert.ToInt64(await ScalarValueAsync(sql, id));

        public async ValueTask DisposeAsync()
        {
            foreach (var (booking, _) in orders)
            {
                // A date change moves the order: its seats are on the departure it holds now.
                var departure = Convert.ToString(await ScalarValueAsync("SELECT td.tour_departure_id FROM"
                    + " tour_booking_details td JOIN booking_items i ON i.id = td.booking_item_id"
                    + " WHERE i.booking_id = @id", booking), CultureInfo.InvariantCulture)!;
                await ScalarValueAsync($"DELETE FROM audit_logs WHERE id > {auditBefore} AND entity_type = 'booking'"
                    + " AND entity_id = @id", booking);
                await ScalarValueAsync("DELETE FROM booking_changes WHERE booking_id = @id", booking);
                var held = await ScalarAsync("SELECT IF(i.status IN ('pending', 'confirmed'), td.adult_count"
                    + " + td.child_count, 0) FROM booking_items i JOIN tour_booking_details td ON"
                    + " td.booking_item_id = i.id WHERE i.booking_id = @id", booking);
                await DeleteBookingAsync(Connections, booking, departure, seats: (int)held);
            }
            foreach (var departure in departures)
                await ScalarValueAsync("DELETE FROM tour_departures WHERE id = @id", departure);
        }

        private static CreateTourBookingRequest Request(string departure, int adults, string plan, string? fareClass) =>
            new(departure, adults, 0, Enumerable.Range(1, adults)
                .Select(i => new PassengerInput($"Khách Hạng Giá {i}", PassengerType.Adult, null)).ToList(),
                PaymentPlan: plan, FareClass: fareClass);

        private async Task<object?> ScalarValueAsync(string sql, string id)
        {
            await using var connection = await Connections.OpenAsync(CancellationToken.None);
            await using var command = new MySqlCommand(sql, connection);
            command.Parameters.AddWithValue("@id", id);
            return await command.ExecuteScalarAsync();
        }

        private async Task<DateOnly> FreeDayAsync(MySqlConnection connection, int fromDay)
        {
            for (var day = fromDay; day < fromDay + 80; day++)
            {
                var date = Clock.Today.AddDays(day);
                await using var taken = new MySqlCommand("""
                    SELECT COUNT(*) FROM tour_departures x JOIN tour_departures t ON t.id = @template
                    WHERE x.tour_id = t.tour_id AND x.departure_location_id = t.departure_location_id
                        AND x.departure_date = @date
                    """, connection);
                taken.Parameters.AddWithValue("@template", template);
                taken.Parameters.AddWithValue("@date", date);
                if (Convert.ToInt64(await taken.ExecuteScalarAsync()) == 0) return date;
            }
            throw new InvalidOperationException("No free date for a test departure.");
        }
    }

    private sealed class NoMail : IEmailSender
    {
        public Task<bool> SendAsync(EmailMessage message, CancellationToken ct) => Task.FromResult(true);
    }
}
