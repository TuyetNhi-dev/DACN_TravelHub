using TravelHub.Api.Common.Http;
using TravelHub.Api.Features.Auth;
using TravelHub.Api.Features.RevenueManagement;

namespace TravelHub.Api.Features.Forecast;

public static class ForecastEndpoints
{
    /// <summary>The chart of one departure (operators, within their view) and "Tính lại" (admins, CSRF).</summary>
    public static void MapForecastEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/admin/departures/{id}/forecast", async (string id, HttpContext http, ForecastService service,
                CancellationToken ct) =>
                Results.Ok(new ItemResponse<DepartureForecastDetailDto>(
                    await service.DetailAsync(http.GetRequiredAccount(), id, ct))))
            .WithTags("Admin")
            .RequireAuthorization();
        app.MapGet("/api/admin/departures/{id}/fare-plan", async (string id, HttpContext http,
                FareAllocationService service, CancellationToken ct) =>
                Results.Ok(new ItemResponse<FareAllocationDto>(
                    await service.DetailAsync(http.GetRequiredAccount(), id, ct))))
            .WithTags("Admin")
            .RequireAuthorization();
        app.MapPost("/api/admin/forecasts/recompute", async (HttpContext http, ForecastService service,
                CancellationToken ct) =>
                Results.Ok(new ItemResponse<ForecastRunDto>(await service.RecomputeAsync(http.GetRequiredAccount(), ct))))
            .WithTags("Admin")
            .RequireAuthorization()
            .AddEndpointFilter<AntiforgeryFilter>();
    }
}
