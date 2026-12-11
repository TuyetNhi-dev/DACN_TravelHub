using Microsoft.Extensions.Options;
using TravelHub.Api.Common.Http;
using TravelHub.Api.Configuration;
using TravelHub.Api.Features.Auth;
using TravelHub.Api.Features.Tickets;

namespace TravelHub.Api.Features.Bookings;

public static class BookingEndpoints
{
    public const string CreateRateLimitPolicy = "booking-create";

    public static void MapBookingEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/bookings").WithTags("Bookings")
            .RequireAuthorization().AddEndpointFilter<AntiforgeryFilter>();

        // Tour checkout may carry the order's own contact phone, so an account without one can still book.
        group.MapPost("/tours", async (CreateTourBookingRequest request, HttpContext http, BookingService service,
                CancellationToken ct) => Created(await service.CreateTourAsync(
                    http.GetRequiredContactUserId(orderHasContact: request.Contact is not null), request, ct)))
            .RequireRateLimiting(CreateRateLimitPolicy);
        group.MapPost("/tours/quote", async (TourQuoteRequest request, HttpContext http, BookingService service,
                CancellationToken ct) => Results.Ok(new ItemResponse<TourQuoteDto>(
                    await service.QuoteTourAsync(http.GetRequiredUserId(), request, ct))))
            .RequireRateLimiting(CreateRateLimitPolicy);
        group.MapPost("/hotels", async (CreateHotelBookingRequest request, HttpContext http, BookingService service,
                CancellationToken ct) => Created(await service.CreateHotelAsync(http.GetRequiredContactUserId(), request, ct)))
            .RequireRateLimiting(CreateRateLimitPolicy);
        group.MapPost("/flights", async (CreateFlightBookingRequest request, HttpContext http,
                BookingService service, CancellationToken ct) =>
                Created(await service.CreateFlightAsync(http.GetRequiredContactUserId(), request, ct)))
            .RequireRateLimiting(CreateRateLimitPolicy);

        group.MapGet("/me", async (HttpContext http, BookingService service, CancellationToken ct) =>
            Results.Ok(ListResponse<BookingSummaryDto>.From(
                await service.ListForCustomerAsync(http.GetRequiredUserId(), ct))));
        group.MapGet("/{id}", async (string id, HttpContext http, BookingService service, CancellationToken ct) =>
            Results.Ok(new ItemResponse<BookingDetailDto>(
                await service.GetForCustomerAsync(http.GetRequiredUserId(), id, ct))));
        group.MapGet("/{id}/ticket", async (string id, HttpContext http, TicketService service,
            CancellationToken ct) => Results.Ok(new ItemResponse<TourTicketDto>(
                await service.GetForCustomerAsync(http.GetRequiredUserId(), id, ct))));
        group.MapPost("/{id}/pay", async (string id, PayBookingRequest request, HttpContext http,
                BookingPaymentService service, CancellationToken ct) => Results.Ok(new ItemResponse<BookingDetailDto>(
                await service.PayAsync(http.GetRequiredUserId(), id, request, ct))))
            .RequireRateLimiting(CreateRateLimitPolicy);
        group.MapPost("/{id}/pay/vnpay", async (string id, HttpContext http, BookingPaymentService service,
                CancellationToken ct) => Results.Ok(new ItemResponse<PayBookingResponse>(
                await service.InitiateVnPayAsync(http.GetRequiredUserId(), id, ClientIp(http), ct))))
            .RequireRateLimiting(CreateRateLimitPolicy);
        group.MapPost("/{id}/pay/sepay", async (string id, HttpContext http, BookingPaymentService service,
                CancellationToken ct) => Results.Ok(new ItemResponse<PayBookingResponse>(
                await service.InitiateSePayAsync(http.GetRequiredUserId(), id, ct))))
            .RequireRateLimiting(CreateRateLimitPolicy);
        // The result page asks; the server checks with SePay itself, never trusting the browser's return URL.
        group.MapPost("/{id}/pay/sepay/verify", async (string id, HttpContext http, BookingPaymentService service,
                CancellationToken ct) => Results.Ok(new ItemResponse<BookingDetailDto>(
                await service.VerifySePayAsync(http.GetRequiredUserId(), id, ct))))
            .RequireRateLimiting(CreateRateLimitPolicy);
        group.MapPut("/{id}/invoice", async (string id, BookingInvoiceInput request, HttpContext http,
            BookingService service, CancellationToken ct) => Results.Ok(new ItemResponse<BookingDetailDto>(
                await service.UpdateInvoiceAsync(http.GetRequiredUserId(), id, request, ct))));
        group.MapPost("/{id}/cancel", async (string id, CancelBookingRequest request, HttpContext http,
            BookingService service, CancellationToken ct) => Results.Ok(new ItemResponse<BookingDetailDto>(
                await service.CancelForCustomerAsync(http.GetRequiredUserId(), id, request, ct))));

        // Public: the tour page and the policy page show the same table the server charges.
        app.MapGet("/api/policies/cancellation", (IOptions<BookingOptions> options) =>
                Results.Ok(ListResponse<CancellationTierDto>.From(options.Value.EffectiveCancellationTiers
                    .Select(tier => new CancellationTierDto(tier.MinDaysBefore, tier.FeePercent)).ToList())))
            .WithTags("Bookings");
    }

    /// <summary>VNPAY expects a dotted IPv4 in vnp_IpAddr; Kestrel reports IPv4 clients as IPv6-mapped.</summary>
    private static string ClientIp(HttpContext http)
    {
        var ip = http.Connection.RemoteIpAddress;
        if (ip is null) return "127.0.0.1";
        return (ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip).ToString();
    }

    private static IResult Created(BookingDetailDto booking) =>
        Results.Created($"/api/bookings/{booking.Id}", new ItemResponse<BookingDetailDto>(booking));
}
