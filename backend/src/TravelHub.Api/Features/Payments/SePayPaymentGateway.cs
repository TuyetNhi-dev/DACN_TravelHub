using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Configuration;

namespace TravelHub.Api.Features.Payments;

public sealed class SePayPaymentGateway(IOptions<SePayOptions> options)
{
    public const string NotConfiguredCode = "sepay_not_configured";
    public string CheckoutUrl => options.Value.CheckoutUrl;

    /// <param name="bookingId">Added to the return URLs so the result page knows which order to check.</param>
    public IReadOnlyDictionary<string, string> CreateCheckoutFields(string invoice, long amount, string description,
        string bookingId)
    {
        var config = options.Value;
        if (!config.IsConfigured)
            throw new ApiException(StatusCodes.Status503ServiceUnavailable,
                "Thanh toán SePay chưa được cấu hình.", NotConfiguredCode);

        var fields = new Dictionary<string, string>
        {
            ["merchant"] = config.MerchantId,
            ["operation"] = "PURCHASE",
            // No payment_method: the customer picks VietQR transfer, NAPAS QR or card on SePay's page,
            // among the methods enabled for the merchant.
            ["order_amount"] = amount.ToString(CultureInfo.InvariantCulture),
            ["currency"] = "VND",
            ["order_invoice_number"] = invoice,
            ["order_description"] = description,
            ["success_url"] = WithBooking(config.SuccessUrl, bookingId),
            ["error_url"] = WithBooking(config.ErrorUrl, bookingId),
            ["cancel_url"] = WithBooking(config.CancelUrl, bookingId),
        };
        fields["signature"] = Sign(fields, config.MerchantSecretKey);
        return fields;
    }

    private static string WithBooking(string url, string bookingId) =>
        $"{url}{(url.Contains('?') ? '&' : '?')}booking={Uri.EscapeDataString(bookingId)}";

    public bool IsValidIpnSecret(string? received)
    {
        var expected = options.Value.IpNSecretKey;
        if (string.IsNullOrEmpty(expected) || string.IsNullOrEmpty(received)) return false;
        var expectedBytes = Encoding.UTF8.GetBytes(expected);
        var receivedBytes = Encoding.UTF8.GetBytes(received);
        return expectedBytes.Length == receivedBytes.Length
            && CryptographicOperations.FixedTimeEquals(expectedBytes, receivedBytes);
    }

    /// <summary>
    /// Order and skip rule from SePay's form docs (developer.sepay.vn, "Form thanh toán", PHP signing code):
    /// swapping fields or signing an empty/"0" value makes SePay reject the checkout.
    /// </summary>
    private static readonly string[] SignedFields =
    [
        "order_amount", "merchant", "currency", "operation", "order_description", "order_invoice_number",
        "customer_id", "payment_method", "success_url", "error_url", "cancel_url",
    ];

    public static string SignedPayload(IReadOnlyDictionary<string, string> fields) =>
        string.Join(',', SignedFields
            .Where(name => fields.TryGetValue(name, out var value) && value is not ("" or "0"))
            .Select(name => $"{name}={fields[name]}"));

    public static string Sign(IReadOnlyDictionary<string, string> fields, string secret)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        return Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes(SignedPayload(fields))));
    }
}
