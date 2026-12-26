using TravelHub.Api.Common.Http;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Auth;

namespace TravelHub.Api.Features.AdminAssistant;

/// <summary>Reads the operator's access from the session, then runs the turn (a customer gets 403 here).</summary>
public sealed class AdminAssistantGateway(AdminAccessService accessService, AdminAssistantService assistant,
    AdminBriefingService briefing)
{
    public async Task<AdminAssistantReplyDto> ChatAsync(Account account, AdminAssistantRequest request,
        CancellationToken ct) =>
        await assistant.ChatAsync(await accessService.RequireAsync(account, ct), request, ct);

    public async Task<AdminBriefingDto> BriefingAsync(Account account, CancellationToken ct) =>
        await briefing.BuildAsync(await accessService.RequireAsync(account, ct), ct);
}

public static class AdminAssistantEndpoints
{
    public const string RateLimitPolicy = "admin-assistant-chat";

    /// <summary>Operators only (STAFF, BRANCH_MANAGER, ADMIN); CSRF header and a per-user rate limit.</summary>
    public static void MapAdminAssistantEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/admin/assistant/chat", async (AdminAssistantRequest request, HttpContext http,
                AdminAssistantGateway gateway, CancellationToken ct) =>
                Results.Ok(new ItemResponse<AdminAssistantReplyDto>(
                    await gateway.ChatAsync(http.GetRequiredAccount(), request, ct))))
            .WithTags("Admin")
            .RequireAuthorization()
            .AddEndpointFilter<AntiforgeryFilter>()
            .RequireRateLimiting(RateLimitPolicy);

        // Read-only, so a GET without CSRF; it may still call the model, hence the same rate limit.
        app.MapGet("/api/admin/assistant/briefing", async (HttpContext http, AdminAssistantGateway gateway,
                CancellationToken ct) =>
                Results.Ok(new ItemResponse<AdminBriefingDto>(await gateway.BriefingAsync(http.GetRequiredAccount(), ct))))
            .WithTags("Admin")
            .RequireAuthorization()
            .RequireRateLimiting(RateLimitPolicy);
    }
}
