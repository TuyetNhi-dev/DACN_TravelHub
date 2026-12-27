using System.Collections.Concurrent;
using System.Globalization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MySqlConnector;
using TravelHub.Api.Common.Email;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Configuration;
using TravelHub.Api.Data;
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

    private static CreateTourBookingRequest Request(string departureId, string plan) => new(departureId, 2, 0, [
        new PassengerInput("Khách Cọc Một", PassengerType.Adult, null),
        new PassengerInput("Khách Cọc Hai", PassengerType.Adult, null)], PaymentPlan: plan);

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
        public ulong Customer { get; private set; }

        public static async Task<Scope> OpenAsync()
        {
            var connections = Connections();
            var mail = new CountingMail();
            var repository = new BookingRepository(connections);
            var options = Options.Create(Settings);
            var emails = new BookingEmailNotifier(repository, mail, Options.Create(new EmailOptions()),
                NullLogger<BookingEmailNotifier>.Instance);
            var bookings = new BookingService(repository, Clock, options, emails, NullLogger<BookingService>.Instance);
            var payments = new BookingPaymentService(repository, bookings, Clock,
                NullLogger<BookingPaymentService>.Instance, new VnPayPaymentGateway(Options.Create(new VnPayOptions())),
                new SePayPaymentGateway(Options.Create(new SePayOptions())),
                new SePayOrderClient(new HttpClient(), Options.Create(new SePayOptions()),
                    NullLogger<SePayOrderClient>.Instance), emails, options);
            var tickets = new TicketService(new TicketRepository(connections), repository,
                Options.Create(new TicketOptions { SigningKey = new string('k', 32) }));
            var scope = new Scope { Connections = connections, Bookings = bookings, Payments = payments,
                Tickets = tickets, Mail = mail };
            scope.Customer = (await FixturesAsync(connections)).Customer;
            scope.auditBefore = (ulong)await scope.CountAsync("SELECT COALESCE(MAX(id), 0) FROM audit_logs", "0");
            return scope;
        }

        /// <summary>A refundable open departure at least 30 days ahead (deposit allowed), and a 2-adult deposit order.
        /// </summary>
        public async Task<BookingDetailDto> DepositOrderAsync()
        {
            var departure = await DepartureAsync(fromDays: 30, toDays: 400);
            var order = await Bookings.CreateTourAsync(Customer, Request(departure, PaymentPlan.Deposit),
                CancellationToken.None);
            orders.Add((order.Id, departure));
            return order;
        }

        public async Task<string> DepartureAsync(int fromDays, int toDays)
        {
            await using var connection = await Connections.OpenAsync(CancellationToken.None);
            await using var command = new MySqlCommand("""
                SELECT d.id FROM tour_departures d JOIN tours t ON t.id = d.tour_id AND t.status = 'published'
                WHERE d.status = 'open' AND d.is_non_refundable = 0 AND d.capacity - d.reserved_seats >= 2
                    AND DATEDIFF(d.departure_date, @today) BETWEEN GREATEST(@from, d.sales_close_days + 1) AND @to
                ORDER BY d.departure_date, d.id LIMIT 1
                """, connection);
            command.Parameters.AddWithValue("@today", Clock.Today);
            command.Parameters.AddWithValue("@from", fromDays);
            command.Parameters.AddWithValue("@to", toDays);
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
