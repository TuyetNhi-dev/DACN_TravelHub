using TravelHub.Api.Common.Http;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.AdminAssistant.Tools;
using TravelHub.Api.Features.Auth;
using TravelHub.Api.Features.ServiceRequests;

namespace TravelHub.Api.Features.AdminAssistant;

/// <summary>Reads the operator's access from the session, then runs the turn (a customer gets 403 here).</summary>
public sealed class AdminAssistantGateway(AdminAccessService accessService, AdminAssistantService assistant,
    AdminBriefingService briefing, AdminDraftService drafts, AdminServiceRequestService serviceRequests,
    BookingLookupTool bookingLookup, AuditReviewService review)
{
    public async Task<AdminAssistantReplyDto> ChatAsync(Account account, AdminAssistantRequest request,
        CancellationToken ct) =>
        await assistant.ChatAsync(await accessService.RequireAsync(account, ct), request, ct);

    public async Task<AdminBriefingDto> BriefingAsync(Account account, CancellationToken ct) =>
        await briefing.BuildAsync(await accessService.RequireAsync(account, ct), ct);

    /// <summary>Admins only: the review reads every branch and names staff.</summary>
    public async Task<AdminReviewDto> ReviewAsync(Account account, int? days, CancellationToken ct) =>
        await review.BuildAsync(await accessService.RequireAdminAsync(account, ct), days, ct);

    /// <summary>Service requests are one national queue (decision 003, Q3): any operator may draft a reply.</summary>
    public async Task<AdminDraftDto> DraftServiceRequestAsync(Account account, string rawId, CancellationToken ct)
    {
        var access = await accessService.RequireAsync(account, ct);
        return await drafts.ServiceRequestAsync(access, await serviceRequests.GetAsync(account, rawId, ct), ct);
    }

    /// <summary>404 for an order outside the operator's view, as on the order page.</summary>
    public async Task<AdminDraftDto> DraftBookingAsync(Account account, string rawId, CancellationToken ct)
    {
        var access = await accessService.RequireAsync(account, ct);
        return await drafts.BookingAsync(access,
            await bookingLookup.FactsAsync(access, ResourceId.Parse(rawId, "id"), ct), ct);
    }
}

public static class AdminAssistantEndpoints
{
    public const string RateLimitPolicy = "admin-assistant-chat";

    /// <summary>Operators only (STAFF, BRANCH_MANAGER, ADMIN), per-user rate limit; POSTs need the CSRF header.
    /// Everything here reads and drafts: nothing is written or sent.</summary>
    public static void MapAdminAssistantEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/admin/assistant/chat", async (AdminAssistantRequest request, HttpContext http,
                AdminAssistantGateway gateway, IHostEnvironment env, CancellationToken ct) =>
            {
                var reply = await gateway.ChatAsync(http.GetRequiredAccount(), request, ct);
                // Development only: the eval script scores which tools ran (docs/testing/admin-assistant-eval.md).
                if (env.IsDevelopment())
                    http.Response.Headers[Assistant.AssistantEndpoints.ToolsHeader] = string.Join(",", reply.ToolsUsed);
                return Results.Ok(new ItemResponse<AdminAssistantReplyDto>(reply));
            })
            .Guarded(csrf: true);
        app.MapPost("/api/admin/assistant/drafts/service-requests/{id}", async (string id, HttpContext http,
                AdminAssistantGateway gateway, CancellationToken ct) =>
                Results.Ok(new ItemResponse<AdminDraftDto>(
                    await gateway.DraftServiceRequestAsync(http.GetRequiredAccount(), id, ct))))
            .Guarded(csrf: true);
        app.MapPost("/api/admin/assistant/drafts/bookings/{id}", async (string id, HttpContext http,
                AdminAssistantGateway gateway, CancellationToken ct) =>
                Results.Ok(new ItemResponse<AdminDraftDto>(
                    await gateway.DraftBookingAsync(http.GetRequiredAccount(), id, ct))))
            .Guarded(csrf: true);
        app.MapGet("/api/admin/assistant/review", async (int? days, HttpContext http, AdminAssistantGateway gateway,
                CancellationToken ct) =>
                Results.Ok(new ItemResponse<AdminReviewDto>(await gateway.ReviewAsync(http.GetRequiredAccount(), days, ct))))
            .Guarded(csrf: false);
        // Read-only, so a GET without CSRF; it may still call the model, hence the same rate limit.
        app.MapGet("/api/admin/assistant/briefing", async (HttpContext http, AdminAssistantGateway gateway,
                CancellationToken ct) =>
                Results.Ok(new ItemResponse<AdminBriefingDto>(await gateway.BriefingAsync(http.GetRequiredAccount(), ct))))
            .Guarded(csrf: false);
    }

    private static RouteHandlerBuilder Guarded(this RouteHandlerBuilder route, bool csrf)
    {
        route.WithTags("Admin").RequireAuthorization().RequireRateLimiting(RateLimitPolicy);
        return csrf ? route.AddEndpointFilter<AntiforgeryFilter>() : route;
    }
}
