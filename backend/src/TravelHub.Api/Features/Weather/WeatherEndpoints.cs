using TravelHub.Api.Common.Http;

namespace TravelHub.Api.Features.Weather;

public static class WeatherEndpoints
{
    /// <summary>
    /// 204 when there is nothing to show (no coordinates, past dates, Open-Meteo down): the page then hides the box.
    /// </summary>
    public static void MapWeatherEndpoints(this IEndpointRouteBuilder app) =>
        app.MapGet("/api/tours/{id}/weather", async (string id, string? from, string? to, WeatherService service,
                CancellationToken ct) =>
            await service.ForTourAsync(id, from, to, ct) is { } report
                ? Results.Ok(new ItemResponse<WeatherReportDto>(report))
                : Results.NoContent())
            .WithTags("Tours");
}
