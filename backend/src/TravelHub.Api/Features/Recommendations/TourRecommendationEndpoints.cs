using TravelHub.Api.Common.Http;

namespace TravelHub.Api.Features.Recommendations;

public static class TourRecommendationEndpoints
{
    public static void MapTourRecommendationEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/tours/{id}/suggestions", async (string id, TourRecommendationService service,
                CancellationToken ct) =>
            Results.Ok(new ItemResponse<TourRecommendationsDto>(await service.GetAsync(id, ct))))
            .WithTags("Tours");
    }
}
