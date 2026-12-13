using TravelHub.Api.Common.Http;
using TravelHub.Api.Features.Auth;

namespace TravelHub.Api.Features.AdminStats;

public static class AdminStatsEndpoints
{
    /// <summary>GET /api/admin/stats: read-only figures; the service checks role and scope.</summary>
    public static void MapAdminStatsEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGroup("/api/admin").WithTags("Admin").RequireAuthorization().AddEndpointFilter<AntiforgeryFilter>()
            .MapGet("/stats", async ([AsParameters] AdminStatsQuery query, HttpContext http, AdminStatsService service,
                CancellationToken ct) => Results.Ok(new ItemResponse<AdminStatsDto>(
                    await service.GetAsync(http.GetRequiredAccount(), query, ct))));
    }
}
