using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Configuration;

namespace TravelHub.Api.Features.Payments;

/// <summary>
/// SePay's order-detail API (GET /v1/order/detail/{order_invoice_number}, Basic auth with merchant id and merchant
/// secret). Lets the server confirm a payment itself when the customer comes back, so a local or offline demo does
/// not depend on the IPN, which SePay cannot deliver to localhost. Nothing from the browser is trusted.
/// </summary>
public sealed class SePayOrderClient(HttpClient http, IOptions<SePayOptions> options, ILogger<SePayOrderClient> logger)
{
    public const string UnavailableCode = "sepay_unavailable";
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(8);

    /// <summary>The approved payment of this order, or null when SePay has none (unknown order, unpaid, cancelled).</summary>
    public async Task<SePayPayment?> FindPaidAsync(string invoiceNumber, CancellationToken ct)
    {
        var config = options.Value;
        if (!config.IsConfigured)
            throw new ApiException(StatusCodes.Status503ServiceUnavailable,
                "Thanh toán SePay chưa được cấu hình.", SePayPaymentGateway.NotConfiguredCode);
        using var request = new HttpRequestMessage(HttpMethod.Get,
            $"{config.ApiUrl.TrimEnd('/')}/v1/order/detail/{Uri.EscapeDataString(invoiceNumber)}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic",
            Convert.ToBase64String(Encoding.UTF8.GetBytes($"{config.MerchantId}:{config.MerchantSecretKey}")));
        try
        {
            using var response = await http.SendAsync(request, ct);
            if (response.StatusCode == HttpStatusCode.NotFound) return null;
            response.EnsureSuccessStatusCode();
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
            return PaidPayment(document.RootElement, invoiceNumber);
        }
        catch (Exception error) when (error is HttpRequestException or JsonException
                                          || (error is TaskCanceledException && !ct.IsCancellationRequested))
        {
            logger.LogWarning(error, "SePay order detail for {Invoice} failed", invoiceNumber);
            throw new ApiException(StatusCodes.Status502BadGateway,
                "Chưa kiểm tra được thanh toán với SePay. Vui lòng thử lại sau ít phút.", UnavailableCode);
        }
    }

    /// <summary>
    /// The first approved payment in the answer. An answer about another invoice is ignored: the caller confirms
    /// the order it asked about, never one named by SePay's reply.
    /// </summary>
    /// <exception cref="JsonException">The answer has no data object.</exception>
    public static SePayPayment? PaidPayment(JsonElement root, string invoiceNumber)
    {
        if (!root.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object)
            throw new JsonException("SePay order detail has no data object.");
        var order = data.Deserialize<SePayOrder>();
        if (order is null || order.InvoiceNumber != invoiceNumber) return null;
        if (!data.TryGetProperty("transactions", out var list) || list.ValueKind != JsonValueKind.Array) return null;
        return list.Deserialize<List<SePayTransaction>>()!
            .Select(transaction => new SePayPayment(order, transaction))
            .FirstOrDefault(payment => payment.IsPaidInVnd);
    }
}
