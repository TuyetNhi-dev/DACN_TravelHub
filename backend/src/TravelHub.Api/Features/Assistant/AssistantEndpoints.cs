using TravelHub.Api.Common.Http;

namespace TravelHub.Api.Features.Assistant;

public static class AssistantEndpoints
{
    public const string RateLimitPolicy = "assistant-chat";
    /// <summary>Tools called this turn, Development only: read by the manual eval (docs/testing/assistant-eval.md).
    /// </summary>
    public const string ToolsHeader = "X-Assistant-Tools";

    /// <summary>Open to guests too: it only reads public tours and pages. CSRF header as every other POST.</summary>
    public static void MapAssistantEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/assistant/chat", async (AssistantChatRequest request, AssistantService service,
                HttpContext http, IHostEnvironment env, CancellationToken ct) =>
            {
                var reply = await service.ChatAsync(request, ct);
                if (env.IsDevelopment()) http.Response.Headers[ToolsHeader] = string.Join(",", reply.ToolsUsed);
                return Results.Ok(new ItemResponse<AssistantReplyDto>(reply));
            })
            .WithTags("Assistant")
            .AddEndpointFilter<AntiforgeryFilter>()
            .RequireRateLimiting(RateLimitPolicy);
    }
}
