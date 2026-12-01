using TravelHub.Api.Common.Http;

namespace TravelHub.Api.Features.Hotels;

public static class HotelEndpoints
{
    public static void MapHotelEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/hotels").WithTags("Hotels");
        group.MapGet("/", async ([AsParameters] HotelSearchQuery query, HotelService service, CancellationToken ct) =>
        {
            if (query.Page is null && query.PageSize is null)
                return Results.Ok(ListResponse<HotelSummaryDto>.From(await service.ListAsync(query, ct)));
            var p = Math.Max(1, query.Page ?? 1);
            var size = Math.Clamp(query.PageSize ?? 12, 1, 100);
            var (rows, total) = await service.ListPagedAsync(query, p, size, ct);
            return Results.Ok(ListResponse<HotelSummaryDto>.Paged(rows, total));
        });
        group.MapGet("/{id}", async (string id, [AsParameters] HotelStayQuery stay, HotelService service,
                CancellationToken ct) =>
            Results.Ok(new ItemResponse<HotelDetailDto>(await service.GetAsync(id, stay, ct))));
    }
}
