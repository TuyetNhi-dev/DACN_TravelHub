using System.Collections.Concurrent;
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
using TravelHub.Api.Features.Admin.Audit;
using TravelHub.Api.Features.Admin.Bookings;
using TravelHub.Api.Features.Admin.CheckIn;
using TravelHub.Api.Features.Auth;
using TravelHub.Api.Features.Bookings;
using TravelHub.Api.Features.Payments;
using TravelHub.Api.Features.Tickets;
using static TravelHub.Api.Tests.LocalTestDatabase;

namespace TravelHub.Api.Tests;

/// <summary>
/// "Đặt cọc 50%" on the real database: the deposit confirms the order and holds the seats, the rest is paid by a new
/// VNPAY transaction recorded once, no e-ticket while owing, one reminder, and the hold-expiry job cancels an
/// overdue order under the cancellation policy (seats back, refund by the formula, a system audit line). Deletes
/// every order it creates with its payments, refunds and audit rows. Opt-in (<see cref="LocalTestDatabase"/>).
/// </summary>
[Collection(LocalTestDatabase.Collection)]
public sealed class DepositDatabaseTests
{
    private static readonly BookingOptions Settings = new() { SimulatedPaymentEnabled = true };
    /// <summary>Placeholder keys: only BookingService reads IsConfigured; no SePay call is made here.</summary>
    private static readonly SePayOptions SePayKeys = new()
        { MerchantId = "test-merchant", MerchantSecretKey = "test-secret", IpNSecretKey = "test-ipn" };

    [DatabaseFact]
    public async Task SePay_is_offered_for_a_full_payment_only_never_for_a_deposit_or_its_balance()
    {
        await using var scope = await Scope.OpenAsync();
        Assert.True((await scope.DepositOrderAsync(plan: PaymentPlan.Full)).CanPaySePay);
        var deposit = await scope.DepositOrderAsync();
        Assert.False(deposit.CanPaySePay);
        var paid = await scope.Payments.PayAsync(scope.Customer, deposit.Id, new PayBookingRequest(null, null),
            CancellationToken.None);
        Assert.True(paid.CanPayBalance);
        Assert.False(paid.CanPaySePay);
    }

    [DatabaseFact]
    public async Task A_deposit_confirms_the_order_and_the_balance_paid_by_vnpay_is_recorded_once()
    {
        await using var scope = await Scope.OpenAsync();
        var order = await scope.DepositOrderAsync();
        Assert.Equal(PaymentPlan.Deposit, order.Payment!.Plan);
        Assert.Equal(DepositRules.Amount(order.Total, Settings.Deposit), order.AmountDueNow);

        var paid = await scope.Payments.PayAsync(scope.Customer, order.Id, new PayBookingRequest(null, null),
            CancellationToken.None);
        Assert.Equal(BookingItemStatus.Confirmed, paid.ItemStatus);
        Assert.Equal(order.Total - order.AmountDueNow, paid.Payment!.BalanceDue);
        Assert.True(paid.CanPayBalance);
        Assert.Equal(409, (await Assert.ThrowsAsync<ApiException>(() => scope.Tickets.GetForCustomerAsync(
            scope.Customer, order.Id, CancellationToken.None))).StatusCode);

        var balance = (long)paid.Payment.BalanceDue;
        // "booking_code-unixMs", as VnPayPaymentGateway.TxnRef builds it: two attempts, two references.
        var stamp = (long)(DateTime.UtcNow - DateTime.UnixEpoch).TotalMilliseconds;
        var txnRef = $"{paid.Code}-{stamp}";
        var wrong = await scope.Payments.ConfirmVnPayAsync($"{paid.Code}-{stamp - 1}", "T1", balance - 1000, "00",
            new Dictionary<string, string>(), CancellationToken.None);
        var first = await scope.Payments.ConfirmVnPayAsync(txnRef, "T2", balance, "00",
            new Dictionary<string, string>(), CancellationToken.None);
        var again = await scope.Payments.ConfirmVnPayAsync(txnRef, "T2", balance, "00",
            new Dictionary<string, string>(), CancellationToken.None);

        Assert.Equal(VnPayConfirmOutcome.AmountMismatch, wrong.Outcome);
        Assert.Equal(VnPayConfirmOutcome.ConfirmBalance, first.Outcome);
        Assert.Equal(VnPayConfirmOutcome.AlreadyProcessed, again.Outcome);
        Assert.Equal(1L, await scope.CountAsync("SELECT COUNT(*) FROM payments WHERE booking_id = @id"
            + " AND purpose = 'balance' AND status = 'succeeded'", order.Id));
        var settled = await scope.Bookings.GetForCustomerAsync(scope.Customer, order.Id, CancellationToken.None);
        Assert.Equal((0m, order.Total), (settled.Payment!.BalanceDue, settled.Payment.AmountPaid));
        Assert.False(settled.CanPayBalance);
    }

    [DatabaseFact]
    public async Task A_deposit_is_refused_under_15_days()
    {
        await using var scope = await Scope.OpenAsync();
        var near = await scope.DepartureAsync(fromDays: 3, toDays: 14);
        var error = await Assert.ThrowsAsync<ApiValidationException>(() => scope.Bookings.CreateTourAsync(
            scope.Customer, Request(near, PaymentPlan.Deposit), CancellationToken.None));
        Assert.Contains("paymentPlan", error.Errors.Keys);
    }

    [DatabaseFact]
    public async Task The_balance_reminder_is_sent_once()
    {
        await using var scope = await Scope.OpenAsync();
        var order = await scope.DepositOrderAsync();
        await scope.Payments.PayAsync(scope.Customer, order.Id, new PayBookingRequest(null, null),
            CancellationToken.None);
        // Due tomorrow: inside the reminder window (2 days before the due day).
        await scope.ExecuteAsync("UPDATE bookings SET balance_due_at = UTC_TIMESTAMP(6) + INTERVAL 1 DAY"
            + " WHERE id = @id", order.Id);

        await scope.Payments.SendBalanceRemindersAsync(CancellationToken.None);
        await scope.Payments.SendBalanceRemindersAsync(CancellationToken.None);

        Assert.Equal(1, scope.Mail.Reminders(order.Code));
    }

    [DatabaseFact]
    public async Task An_overdue_deposit_order_is_cancelled_under_the_policy_and_gives_its_seats_back()
    {
        await using var scope = await Scope.OpenAsync();
        var order = await scope.DepositOrderAsync();
        var paid = await scope.Payments.PayAsync(scope.Customer, order.Id, new PayBookingRequest(null, null),
            CancellationToken.None);
        var seatsBefore = await scope.CountAsync("SELECT d.reserved_seats FROM tour_departures d JOIN"
            + " tour_booking_details td ON td.tour_departure_id = d.id JOIN booking_items i ON"
            + " i.id = td.booking_item_id WHERE i.booking_id = @id", order.Id);
        await scope.ExecuteAsync("UPDATE bookings SET balance_due_at = UTC_TIMESTAMP(6) - INTERVAL 1 MINUTE"
            + " WHERE id = @id", order.Id);

        await scope.Payments.ExpireHoldsAsync(CancellationToken.None);

        var cancelled = await scope.Bookings.GetForCustomerAsync(scope.Customer, order.Id, CancellationToken.None);
        Assert.Equal(BookingItemStatus.Cancelled, cancelled.ItemStatus);
        Assert.Equal(0m, cancelled.Payment!.BalanceDue);
        Assert.Equal(seatsBefore - 2, await scope.CountAsync("SELECT d.reserved_seats FROM tour_departures d JOIN"
            + " tour_booking_details td ON td.tour_departure_id = d.id JOIN booking_items i ON"
            + " i.id = td.booking_item_id WHERE i.booking_id = @id", order.Id));
        var expected = CancellationPolicy.Quote(order.Total, order.AmountDueNow!.Value, order.StartDate!.Value,
            Clock.Today, false, Settings.EffectiveCancellationTiers).RefundAmount;
        Assert.Equal((long)expected, await scope.CountAsync("SELECT COALESCE(SUM(r.amount), 0) FROM refunds r JOIN"
            + " payments p ON p.id = r.payment_id WHERE p.booking_id = @id", order.Id));
        Assert.Equal(1L, await scope.CountAsync("SELECT COUNT(*) FROM audit_logs WHERE entity_type = 'booking'"
            + " AND entity_id = @id AND actor_user_id IS NULL AND action = 'booking.cancel'", order.Id));
        Assert.True(scope.Mail.Cancellations(paid.Code) >= 1);
    }

    [DatabaseFact]
    public async Task A_deposit_order_still_owing_cannot_be_checked_in()
    {
        await using var scope = await Scope.OpenAsync();
        var order = await scope.DepositOrderAsync();
        await scope.Payments.PayAsync(scope.Customer, order.Id, new PayBookingRequest(null, null),
            CancellationToken.None);
        var departure = scope.DepartureOf(order.Id);
        var passenger = (ulong)await scope.CountAsync("SELECT MIN(p.id) FROM booking_passengers p JOIN booking_items i"
            + " ON i.id = p.booking_item_id WHERE i.booking_id = @id", order.Id);
        // Check-in needs a departure that will run; borrow the status for the test and put it back.
        var status = await scope.ScalarTextAsync($"SELECT status FROM tour_departures WHERE id = {departure}");
        await scope.ExecuteAsync($"UPDATE tour_departures SET status = 'guaranteed' WHERE id = {departure}", order.Id);
        try
        {
            var error = await Assert.ThrowsAsync<ApiException>(() => new CheckInRepository(scope.Connections)
                .CheckInAsync(ulong.Parse(departure, CultureInfo.InvariantCulture), [passenger], scope.AdminId,
                    (_, _) => new AuditEntry(scope.AdminId, AuditActions.BookingCheckIn, AuditEntities.Booking, order.Id,
                        null, null, "Thử check-in", null), CancellationToken.None));
            Assert.Equal(409, error.StatusCode);
            Assert.Contains("còn nợ", error.Message);
        }
        finally
        {
            await scope.ExecuteAsync($"UPDATE tour_departures SET status = '{status}' WHERE id = {departure}",
                order.Id);
        }
    }

    [DatabaseFact]
    public async Task Removing_a_traveller_from_a_deposit_order_follows_the_formula()
    {
        await using var scope = await Scope.OpenAsync();
        var order = await scope.DepositOrderAsync(children: 1);
        var paid = await scope.Payments.PayAsync(scope.Customer, order.Id, new PayBookingRequest(null, null),
            CancellationToken.None);
        var service = scope.PartialCancellations();
        var detail = await scope.Staff.GetAsync(scope.Admin, order.Id, CancellationToken.None);
        var child = detail.Passengers.Single(p => p.PassengerType == PassengerType.Child).Id!;

        var quote = await service.QuoteAsync(scope.Admin, order.Id, child, CancellationToken.None);
        var after = await service.CancelAsync(scope.Admin, order.Id,
            new PartialCancelRequest([child], quote.PolicyRefund, quote.PolicyRefund, "Bé không đi được"),
            CancellationToken.None);

        var expected = CancellationPolicy.Settle(quote.Fee, order.Total - quote.CancelledAmount,
            order.Total - paid.Payment!.BalanceDue);
        Assert.Equal((expected.Refund, expected.Balance), (quote.PolicyRefund, quote.BalanceAfter));
        Assert.Equal(0m, quote.PolicyRefund); // the deposit covers less than the new total plus the fee
        Assert.Equal(expected.Balance, after.Payment!.BalanceDue);
        Assert.Equal(order.Total - quote.CancelledAmount, after.Payment.OrderValue);
        Assert.Equal(0L, await scope.CountAsync("SELECT COUNT(*) FROM refunds r JOIN payments p ON"
            + " p.id = r.payment_id WHERE p.booking_id = @id", order.Id));
    }

    [DatabaseFact]
    public async Task Cancelling_a_paid_order_after_removing_a_traveller_refunds_by_the_value_left()
    {
        await using var scope = await Scope.OpenAsync();
        var order = await scope.DepositOrderAsync(children: 1, plan: PaymentPlan.Full);
        await scope.Payments.PayAsync(scope.Customer, order.Id, new PayBookingRequest(null, null),
            CancellationToken.None);
        var detail = await scope.Staff.GetAsync(scope.Admin, order.Id, CancellationToken.None);
        var child = detail.Passengers.Single(p => p.PassengerType == PassengerType.Child).Id!;
        var service = scope.PartialCancellations();
        var quote = await service.QuoteAsync(scope.Admin, order.Id, child, CancellationToken.None);
        await service.CancelAsync(scope.Admin, order.Id,
            new PartialCancelRequest([child], quote.PolicyRefund, quote.PolicyRefund, "Bé ốm"), CancellationToken.None);

        var before = await scope.Bookings.GetForCustomerAsync(scope.Customer, order.Id, CancellationToken.None);
        var cancelQuote = before.CancellationQuote!;
        await scope.Bookings.CancelForCustomerAsync(scope.Customer, order.Id, new CancelBookingRequest(cancelQuote.RefundAmount),
            CancellationToken.None);

        var valueLeft = order.Total - quote.CancelledAmount;
        var expected = CancellationPolicy.Quote(valueLeft, valueLeft, order.StartDate!.Value, Clock.Today, false,
            Settings.EffectiveCancellationTiers);
        Assert.Equal((expected.Fee, expected.RefundAmount), (cancelQuote.Fee, cancelQuote.RefundAmount));
        var refunded = await scope.CountAsync("SELECT COALESCE(SUM(r.amount), 0) FROM refunds r JOIN payments p"
            + " ON p.id = r.payment_id WHERE p.booking_id = @id", order.Id);
        Assert.Equal((long)(quote.PolicyRefund + expected.RefundAmount), refunded);
        Assert.True(refunded <= (long)order.Total, "Refunds must never pass what was collected.");
    }

    private static CreateTourBookingRequest Request(string departureId, string plan, int children = 0) =>
        new(departureId, 2, children, [
            new PassengerInput("Khách Cọc Một", PassengerType.Adult, null),
            new PassengerInput("Khách Cọc Hai", PassengerType.Adult, null),
            .. Enumerable.Range(0, children).Select(_ => new PassengerInput("Bé Cọc Ba", PassengerType.Child, null))],
            PaymentPlan: plan);

    /// <summary>Services on the local database, the demo customer, and cleanup of every order made through it.
    /// </summary>
    private sealed class Scope : IAsyncDisposable
    {
        private readonly List<(string Booking, string Departure)> orders = [];
        private ulong auditBefore;

        public required MySqlConnectionFactory Connections { get; init; }
        public required BookingService Bookings { get; init; }
        public required BookingPaymentService Payments { get; init; }
        public required TicketService Tickets { get; init; }
        public required CountingMail Mail { get; init; }
        public required AdminBookingService Staff { get; init; }
        public required BookingRepository Repository { get; init; }
        public required BookingEmailNotifier Emails { get; init; }
        public ulong Customer { get; private set; }
        public ulong AdminId { get; private set; }

        public Account Admin => new(new AuthUserDto(AdminId.ToString(CultureInfo.InvariantCulture), "Quản trị",
            "quantri@saihanh.example", null, [new RoleAssignmentDto(RoleCodes.Admin, RoleScopes.Global, null, null)]),
            "hash", null, AccountStatus.Active);

        public PartialCancellationService PartialCancellations() => new(
            new AdminAccessService(new OrganizationRepository(Connections)), Repository, Staff, Clock,
            Options.Create(Settings), Emails, NullLogger<PartialCancellationService>.Instance);

        public string DepartureOf(string bookingId) => orders.Single(o => o.Booking == bookingId).Departure;

        public static async Task<Scope> OpenAsync()
        {
            var connections = Connections();
            var mail = new CountingMail();
            var repository = new BookingRepository(connections);
            var options = Options.Create(Settings);
            var emails = new BookingEmailNotifier(repository, mail, Options.Create(new EmailOptions()),
                NullLogger<BookingEmailNotifier>.Instance);
            var bookings = new BookingService(repository, Clock, options, Options.Create(SePayKeys), emails,
                NullLogger<BookingService>.Instance);
            var payments = new BookingPaymentService(repository, bookings, Clock,
                NullLogger<BookingPaymentService>.Instance, new VnPayPaymentGateway(Options.Create(new VnPayOptions())),
                new SePayPaymentGateway(Options.Create(new SePayOptions())),
                new SePayOrderClient(new HttpClient(), Options.Create(new SePayOptions()),
                    NullLogger<SePayOrderClient>.Instance), emails, options);
            var tickets = new TicketService(new TicketRepository(connections), repository,
                Options.Create(new TicketOptions { SigningKey = new string('k', 32) }));
            var staff = new AdminBookingService(repository, new AdminAccessService(new OrganizationRepository(connections)),
                Clock, options, emails, NullLogger<AdminBookingService>.Instance);
            var scope = new Scope { Connections = connections, Bookings = bookings, Payments = payments,
                Tickets = tickets, Mail = mail, Staff = staff, Repository = repository, Emails = emails };
            scope.Customer = (await FixturesAsync(connections)).Customer;
            scope.AdminId = (ulong)await scope.CountAsync(
                "SELECT id FROM users WHERE email = 'quantri@saihanh.example'", "0");
            scope.auditBefore = (ulong)await scope.CountAsync("SELECT COALESCE(MAX(id), 0) FROM audit_logs", "0");
            return scope;
        }

        /// <summary>A refundable open departure at least 30 days ahead (deposit allowed), and a 2-adult deposit order.
        /// </summary>
        public async Task<BookingDetailDto> DepositOrderAsync(int children = 0, string plan = PaymentPlan.Deposit)
        {
            var departure = await DepartureAsync(fromDays: 30, toDays: 400, seats: 2 + children);
            var order = await Bookings.CreateTourAsync(Customer, Request(departure, plan, children),
                CancellationToken.None);
            orders.Add((order.Id, departure));
            return order;
        }

        public async Task<string> DepartureAsync(int fromDays, int toDays, int seats = 2)
        {
            await using var connection = await Connections.OpenAsync(CancellationToken.None);
            await using var command = new MySqlCommand("""
                SELECT d.id FROM tour_departures d JOIN tours t ON t.id = d.tour_id AND t.status = 'published'
                WHERE d.status = 'open' AND d.is_non_refundable = 0 AND d.capacity - d.reserved_seats >= @seats
                    AND DATEDIFF(d.departure_date, @today) BETWEEN GREATEST(@from, d.sales_close_days + 1) AND @to
                ORDER BY d.departure_date, d.id LIMIT 1
                """, connection);
            command.Parameters.AddWithValue("@today", Clock.Today);
            command.Parameters.AddWithValue("@from", fromDays);
            command.Parameters.AddWithValue("@to", toDays);
            command.Parameters.AddWithValue("@seats", seats);
            return Convert.ToString(await command.ExecuteScalarAsync() ?? throw new InvalidOperationException(
                $"Needs an open refundable departure {fromDays}–{toDays} days ahead."), CultureInfo.InvariantCulture)!;
        }

        public async Task<long> CountAsync(string sql, string bookingId)
        {
            await using var connection = await Connections.OpenAsync(CancellationToken.None);
            await using var command = new MySqlCommand(sql, connection);
            command.Parameters.AddWithValue("@id", bookingId);
            return Convert.ToInt64(await command.ExecuteScalarAsync());
        }

        public async Task<string> ScalarTextAsync(string sql)
        {
            await using var connection = await Connections.OpenAsync(CancellationToken.None);
            await using var command = new MySqlCommand(sql, connection);
            return Convert.ToString(await command.ExecuteScalarAsync(), CultureInfo.InvariantCulture)!;
        }

        public async Task ExecuteAsync(string sql, string bookingId)
        {
            await using var connection = await Connections.OpenAsync(CancellationToken.None);
            await using var command = new MySqlCommand(sql, connection);
            command.Parameters.AddWithValue("@id", bookingId);
            await command.ExecuteNonQueryAsync();
        }

        public async ValueTask DisposeAsync()
        {
            foreach (var (booking, departure) in orders)
            {
                await ExecuteAsync($"DELETE FROM audit_logs WHERE id > {auditBefore} AND entity_type = 'booking'"
                    + " AND entity_id = @id", booking);
                await ExecuteAsync("DELETE FROM booking_changes WHERE booking_id = @id", booking);
                var held = await CountAsync("SELECT IF(i.status IN ('pending', 'confirmed'), td.adult_count"
                    + " + td.child_count, 0) FROM booking_items i JOIN tour_booking_details td ON"
                    + " td.booking_item_id = i.id WHERE i.booking_id = @id", booking);
                await DeleteBookingAsync(Connections, booking, departure, seats: (int)held);
            }
        }
    }

    /// <summary>Counts the emails per order code and kind (no real mail is sent).</summary>
    private sealed class CountingMail : IEmailSender
    {
        private readonly ConcurrentBag<EmailMessage> sent = [];

        public int Reminders(string code) => sent.Count(m => m.TextBody.Contains(code)
            && m.Subject.Contains("Nhắc thanh toán", StringComparison.Ordinal));

        public int Cancellations(string code) => sent.Count(m => m.TextBody.Contains(code)
            && m.Subject.Contains("hủy", StringComparison.OrdinalIgnoreCase));

        public Task<bool> SendAsync(EmailMessage message, CancellationToken ct)
        {
            sent.Add(message);
            return Task.FromResult(true);
        }
    }
}
