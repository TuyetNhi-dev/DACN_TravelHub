using TravelHub.Api.Features.Bookings;
using System.Text.Json.Serialization;

namespace TravelHub.Api.Features.Payments;

public static class SePayEndpoints
{
    public static void MapSePayEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/payments/sepay/ipn", async (HttpRequest http, SePayIpnRequest request,
                SePayPaymentGateway gateway, BookingPaymentService payments, CancellationToken ct) =>
            {
                if (!gateway.IsValidIpnSecret(http.Headers["X-Secret-Key"].FirstOrDefault()))
                    return Results.Unauthorized();
                var accepted = await payments.HandleSePayIpnAsync(request, ct);
                return accepted ? Results.Ok(new { success = true }) : Results.BadRequest(new { success = false });
            })
            .WithTags("Payments").AllowAnonymous();
    }
}

public sealed record SePayIpnRequest([property: JsonPropertyName("timestamp")] long Timestamp,
    [property: JsonPropertyName("notification_type")] string NotificationType,
    [property: JsonPropertyName("order")] SePayOrder Order,
    [property: JsonPropertyName("transaction")] SePayTransaction Transaction)
{
    public string OrderStatus => Order.OrderStatus;
    public string InvoiceNumber => Order.InvoiceNumber;
    public string TransactionStatus => Transaction.TransactionStatus;
    public string TransactionType => Transaction.TransactionType;
    public string TransactionId => Transaction.TransactionId;
    public string Currency => Order.Currency;
    public long OrderAmount => ParseVnd(Order.Amount);
    public string TransactionCurrency => Transaction.Currency;
    public long Amount => ParseVnd(Transaction.Amount);

    private const string OrderPaid = "ORDER_PAID";
    private const string Captured = "CAPTURED";
    private const string Approved = "APPROVED";
    private const string Payment = "PAYMENT";
    private const string Vnd = "VND";

    /// <summary>
    /// A captured, approved payment in VND whose order and transaction amounts agree. Amounts that do not parse
    /// as whole VND read as 0, so they must not count as agreeing.
    /// </summary>
    public bool IsPaidInVnd => NotificationType == OrderPaid && OrderStatus == Captured
        && TransactionStatus == Approved && TransactionType == Payment && Currency == Vnd
        && TransactionCurrency == Vnd && Amount > 0 && OrderAmount == Amount;

    /// <summary>Kept on the payment row for staff; never the IPN secret.</summary>
    public Dictionary<string, string> Metadata() => new()
    {
        ["notificationType"] = NotificationType, ["orderStatus"] = OrderStatus,
        ["transactionStatus"] = TransactionStatus, ["invoiceNumber"] = InvoiceNumber,
        // What the customer chose on SePay's page (BANK_TRANSFER, NAPAS_BANK_TRANSFER or CARD).
        ["paymentMethod"] = Transaction.PaymentMethod ?? "",
    };

    private static long ParseVnd(string raw) => decimal.TryParse(raw, System.Globalization.NumberStyles.Number,
        System.Globalization.CultureInfo.InvariantCulture, out var amount) && amount >= 0
        && amount <= long.MaxValue && decimal.Truncate(amount) == amount
        ? (long)amount
        : 0;
}

public sealed record SePayOrder(
    [property: JsonPropertyName("order_status")] string OrderStatus,
    [property: JsonPropertyName("order_currency")] string Currency,
    [property: JsonPropertyName("order_amount")] string Amount,
    [property: JsonPropertyName("order_invoice_number")] string InvoiceNumber);
public sealed record SePayTransaction(
    [property: JsonPropertyName("transaction_status")] string TransactionStatus,
    [property: JsonPropertyName("transaction_type")] string TransactionType,
    [property: JsonPropertyName("transaction_id")] string TransactionId,
    [property: JsonPropertyName("transaction_amount")] string Amount,
    [property: JsonPropertyName("transaction_currency")] string Currency,
    [property: JsonPropertyName("payment_method")] string? PaymentMethod = null);
