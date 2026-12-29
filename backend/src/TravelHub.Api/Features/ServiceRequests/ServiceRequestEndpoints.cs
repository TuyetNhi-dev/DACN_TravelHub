using TravelHub.Api.Common.Http;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Auth;

namespace TravelHub.Api.Features.ServiceRequests;

public static class ServiceRequestEndpoints
{
    /// <summary>Per client IP (see SecurityRegistration: forwarded headers are trusted from loopback only).</summary>
    public const string CreateRateLimitPolicy = "service-request-create";
    /// <summary>Messages per signed-in user (customer reply or staff reply, which also sends an email).</summary>
    public const string MessageRateLimitPolicy = "service-request-message";

    public static void MapServiceRequestEndpoints(this IEndpointRouteBuilder app)
    {
        // Anonymous like /api/auth/register, but still CSRF-protected and rate limited.
        var publicGroup = app.MapGroup("/api/service-requests").WithTags("Service requests")
            .AddEndpointFilter<AntiforgeryFilter>();
        publicGroup.MapPost("/", async (CreateServiceRequestRequest request, HttpContext http,
                ServiceRequestService service, CancellationToken ct) =>
            {
                // Signed in: the request is theirs under "Yêu cầu của tôi". The id comes from the session only.
                var userId = http.FindAccount() is { } account ? AdminAccessService.UserId(account) : (ulong?)null;
                var created = await service.CreateAsync(request, userId, ct);
                return Results.Created($"/api/service-requests/{created.Code}",
                    new ItemResponse<ServiceRequestCreatedDto>(created));
            })
            .RequireRateLimiting(CreateRateLimitPolicy);

        var admin = app.MapGroup("/api/admin/service-requests").WithTags("Admin")
            .RequireAuthorization().AddEndpointFilter<AntiforgeryFilter>();
        admin.MapGet("/", async (string? q, string? serviceType, string? status, int? page, int? pageSize,
            HttpContext http, AdminServiceRequestService service, CancellationToken ct) =>
        {
            var (rows, total) = await service.ListAsync(http.GetRequiredAccount(), q, serviceType, status, page,
                pageSize, ct);
            return Results.Ok(ListResponse<ServiceRequestSummaryDto>.Paged(rows, total));
        });
        admin.MapGet("/new-count", async (HttpContext http, AdminServiceRequestService service,
            CancellationToken ct) => Results.Ok(new ItemResponse<ServiceRequestCountDto>(
                await service.CountNewAsync(http.GetRequiredAccount(), ct))));
        admin.MapGet("/{id}", async (string id, HttpContext http, ServiceRequestReplyService service,
            CancellationToken ct) => Item(await service.OpenAsync(http.GetRequiredAccount(), id, ct)));
        admin.MapPost("/{id}/replies", async (string id, SendServiceRequestMessageRequest request, HttpContext http,
                ServiceRequestReplyService service, CancellationToken ct) =>
                Item(await service.ReplyAsync(http.GetRequiredAccount(), id, request, ct)))
            .RequireRateLimiting(MessageRateLimitPolicy);
        admin.MapPost("/{id}/messages/{messageId}/resend", async (string id, string messageId, HttpContext http,
                ServiceRequestReplyService service, CancellationToken ct) =>
                Item(await service.ResendAsync(http.GetRequiredAccount(), id, messageId, ct)))
            .RequireRateLimiting(MessageRateLimitPolicy);
        admin.MapPost("/{id}/status", async (string id, UpdateServiceRequestStatusRequest request, HttpContext http,
            AdminServiceRequestService service, CancellationToken ct) =>
            Item(await service.UpdateStatusAsync(http.GetRequiredAccount(), id, request, ct)));
        admin.MapPost("/{id}/notes", async (string id, AddServiceRequestNoteRequest request, HttpContext http,
            AdminServiceRequestService service, CancellationToken ct) =>
            Item(await service.AddNoteAsync(http.GetRequiredAccount(), id, request, ct)));
        admin.MapPost("/{id}/assign-to-me", async (string id, HttpContext http, AdminServiceRequestService service,
            CancellationToken ct) => Item(await service.AssignToMeAsync(http.GetRequiredAccount(), id, ct)));
        admin.MapPost("/{id}/unassign", async (string id, HttpContext http, AdminServiceRequestService service,
            CancellationToken ct) => Item(await service.UnassignAsync(http.GetRequiredAccount(), id, ct)));
        MapMine(app);
    }

    private static void MapMine(IEndpointRouteBuilder app)
    {
        var mine = app.MapGroup("/api/me/service-requests").WithTags("Service requests")
            .RequireAuthorization().AddEndpointFilter<AntiforgeryFilter>();
        mine.MapGet("/", async (HttpContext http, MyServiceRequestService service, CancellationToken ct) =>
            Results.Ok(ListResponse<MyServiceRequestSummaryDto>.From(
                await service.ListAsync(http.GetRequiredUserId(), ct))));
        mine.MapGet("/unread-count", async (HttpContext http, MyServiceRequestService service, CancellationToken ct) =>
            Results.Ok(new ItemResponse<ServiceRequestCountDto>(
                await service.CountUnreadAsync(http.GetRequiredUserId(), ct))));
        mine.MapGet("/{id}", async (string id, HttpContext http, MyServiceRequestService service,
            CancellationToken ct) => Results.Ok(new ItemResponse<MyServiceRequestDetailDto>(
                await service.OpenAsync(http.GetRequiredUserId(), id, ct))));
        mine.MapPost("/{id}/messages", async (string id, SendServiceRequestMessageRequest request, HttpContext http,
                MyServiceRequestService service, CancellationToken ct) =>
                Results.Ok(new ItemResponse<MyServiceRequestDetailDto>(
                    await service.ReplyAsync(http.GetRequiredUserId(), id, request, ct))))
            .RequireRateLimiting(MessageRateLimitPolicy);
    }

    private static IResult Item(ServiceRequestDetailDto detail) =>
        Results.Ok(new ItemResponse<ServiceRequestDetailDto>(detail));
}
