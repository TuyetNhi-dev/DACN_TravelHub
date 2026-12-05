using TravelHub.Api.Common.Http;
using TravelHub.Api.Features.Bookings;

namespace TravelHub.Api.Features.Payments;

public static class VnPayEndpoints
{
    public static void MapVnPayEndpoints(this IEndpointRouteBuilder app)
    {
        // Anonymous on purpose: VNPAY's server and the returning browser carry no session or antiforgery token.
        // The HMAC signature is the authentication and is checked before any parameter is used.
        var group = app.MapGroup("/api/payments/vnpay").WithTags("Payments").AllowAnonymous();

        group.MapGet("/ipn", async (HttpRequest request, BookingPaymentService service, CancellationToken ct) =>
        {
            var result = await service.HandleVnPayCallbackAsync(QueryOf(request), ct);
            return Results.Ok(VnPayResponses.ToIpn(result.Outcome));
        });
        // Called by the /payment/result page with VNPAY's query string. Also confirms the booking, because the
        // IPN cannot reach a localhost backend in sandbox; whichever arrives first wins.
        group.MapGet("/return", async (HttpRequest request, BookingPaymentService service, CancellationToken ct) =>
        {
            var result = await service.HandleVnPayCallbackAsync(QueryOf(request), ct);
            return Results.Ok(new ItemResponse<VnPayReturnDto>(VnPayResponses.ToReturn(result)));
        });
    }

    private static Dictionary<string, string> QueryOf(HttpRequest request) =>
        request.Query.ToDictionary(pair => pair.Key, pair => pair.Value.ToString());
}
