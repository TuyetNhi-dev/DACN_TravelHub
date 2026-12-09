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
    public const string Source = "ipn";
    private const string OrderPaid = "ORDER_PAID";

    public SePayPayment Payment => new(Order, Transaction);
    public bool IsPaidInVnd => NotificationType == OrderPaid && Payment.IsPaidInVnd;
}

/// <summary>Order fields; the IPN's <c>order</c> and the order-detail API's <c>data</c> use the same names.</summary>
public sealed record SePayOrder(
    [property: JsonPropertyName("order_status")] string OrderStatus,
    [property: JsonPropertyName("order_currency")] string Currency,
    [property: JsonPropertyName("order_amount")] string Amount,
    [property: JsonPropertyName("order_invoice_number")] string InvoiceNumber);

/// <summary>
/// The IPN's <c>transaction</c> or one of the order-detail API's <c>transactions</c>; only the IPN sends
/// <c>transaction_id</c>.
/// </summary>
public sealed record SePayTransaction(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("transaction_status")] string TransactionStatus,
    [property: JsonPropertyName("transaction_type")] string TransactionType,
    [property: JsonPropertyName("transaction_amount")] string Amount,
    [property: JsonPropertyName("transaction_currency")] string Currency,
    [property: JsonPropertyName("payment_method")] string? PaymentMethod = null,
    [property: JsonPropertyName("transaction_id")] string? TransactionId = null);
