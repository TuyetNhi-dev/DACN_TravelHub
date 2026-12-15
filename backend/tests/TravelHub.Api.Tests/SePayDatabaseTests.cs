using System.Globalization;
using System.Net;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TravelHub.Api.Configuration;
using TravelHub.Api.Features.Bookings;
using TravelHub.Api.Features.Payments;
using static TravelHub.Api.Tests.LocalTestDatabase;

namespace TravelHub.Api.Tests;

/// <summary>
/// The SePay IPN and the result-page check report the same payment with different transaction ids: it must be
/// recorded once, with no refund. Real database, opt-in (see <see cref="LocalTestDatabase"/>).
/// </summary>
[Collection(LocalTestDatabase.Collection)]
public sealed class SePayDatabaseTests
{
    [DatabaseFact]
    public async Task Ipn_then_result_page_check_records_one_payment_and_no_refund()
    {
        var connections = Connections();
        var (customerId, departureId) = await FixturesAsync(connections);
        var (repository, bookings, emails) = Services(connections);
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
            var payments = new BookingPaymentService(repository, bookings, Clock,
                NullLogger<BookingPaymentService>.Instance, new VnPayPaymentGateway(Options.Create(new VnPayOptions())),
                new SePayPaymentGateway(options), orders, emails,
                Options.Create(new BookingOptions()));

            Assert.True(await payments.HandleSePayIpnAsync(Ipn(booking), CancellationToken.None));
            var after = await payments.VerifySePayAsync(customerId, booking.Id, CancellationToken.None);

            Assert.Equal(BookingItemStatus.Confirmed, after.ItemStatus);
            Assert.Equal(1L,
                await CountAsync(connections, "SELECT COUNT(*) FROM payments WHERE booking_id = @id", booking.Id));
            Assert.Equal(0L, await CountAsync(connections, """
                SELECT COUNT(*) FROM refunds r JOIN booking_items i ON i.id = r.booking_item_id
                WHERE i.booking_id = @id
                """, booking.Id));
        }
        finally
        {
            await DeleteBookingAsync(connections, booking.Id, departureId, seats: 1);
        }
    }

    private static SePayIpnRequest Ipn(BookingDetailDto booking) => new(1_765_000_000, "ORDER_PAID",
        new SePayOrder("CAPTURED", "VND", Vnd(booking.Total) + ".00", booking.Code),
        new SePayTransaction("ipn-transaction-id", "APPROVED", "PAYMENT", Vnd(booking.Total), "VND", "CARD", "68ba94"));

    private static string Vnd(decimal amount) => amount.ToString("0", CultureInfo.InvariantCulture);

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
