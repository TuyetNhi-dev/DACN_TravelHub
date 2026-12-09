namespace TravelHub.Api.Configuration;

public sealed class SePayOptions
{
    public const string SectionName = "SePay";

    public string MerchantId { get; init; } = "";
    public string MerchantSecretKey { get; init; } = "";
    public string IpNSecretKey { get; init; } = "";
    public string CheckoutUrl { get; init; } = "https://pay-sandbox.sepay.vn/v1/checkout/init";
    /// <summary>REST API host (order detail); production is https://pgapi.sepay.vn.</summary>
    public string ApiUrl { get; init; } = "https://pgapi-sandbox.sepay.vn";
    public string SuccessUrl { get; init; } = "http://localhost:3000/payment/result?provider=sepay";
    public string ErrorUrl { get; init; } = "http://localhost:3000/payment/result?provider=sepay&status=failed";
    public string CancelUrl { get; init; } = "http://localhost:3000/payment/result?provider=sepay&status=cancelled";

    /// <summary>
    /// Production and sandbox checkout pages; the frontend posts only to these (SEPAY_CHECKOUT_ORIGINS in
    /// frontend/src/services/payments.ts), so another CheckoutUrl counts as not configured instead of failing later.
    /// </summary>
    public static readonly IReadOnlySet<string> CheckoutHosts =
        new HashSet<string> { "pay.sepay.vn", "pay-sandbox.sepay.vn" };

    public bool IsConfigured => !string.IsNullOrWhiteSpace(MerchantId)
        && !string.IsNullOrWhiteSpace(MerchantSecretKey)
        && !string.IsNullOrWhiteSpace(IpNSecretKey)
        && Uri.TryCreate(CheckoutUrl, UriKind.Absolute, out var checkout)
        && checkout.Scheme == Uri.UriSchemeHttps && CheckoutHosts.Contains(checkout.Host);
}
