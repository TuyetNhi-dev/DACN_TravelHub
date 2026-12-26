using System.Text.Json;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Assistant;

namespace TravelHub.Api.Features.AdminAssistant;

/// <summary>A tool call as run: the JSON the model gets back, and the tool's output when it ran.</summary>
/// <param name="Ran">The tool executed, even if it then refused its input (an order outside the scope); false only
/// when the registry refused the call (unknown tool or outside the role).</param>
public sealed record AdminToolCallResult(JsonElement Result, AdminToolResult? Output, bool Ran = true);

/// <summary>
/// The tools of the back-office assistant, filtered by role twice: before the model sees them, and again when it calls
/// one (a call outside the role is refused, not run, and logged). Arguments not declared in a tool's schema are
/// dropped, so a model inventing "branchId" or "scope" reaches nothing.
/// </summary>
public sealed class AdminToolRegistry(IEnumerable<IAdminTool> tools, ILogger<AdminToolRegistry> logger)
{
    private readonly IReadOnlyList<IAdminTool> all = tools.ToList();

    public IReadOnlyList<IAdminTool> For(AdminAccess access)
    {
        var level = AdminRoleLevels.Of(access);
        return all.Where(tool => tool.MinimumRole <= level).ToList();
    }

    public IReadOnlyList<AiToolDefinition> Definitions(AdminAccess access) =>
        For(access).Select(tool => new AiToolDefinition(tool.Name, tool.Description, tool.Parameters)).ToList();

    public async Task<AdminToolCallResult> ExecuteAsync(AdminAccess access, AiToolCall call, CancellationToken ct)
    {
        var tool = For(access).FirstOrDefault(t => t.Name == call.Name);
        if (tool is null)
        {
            logger.LogWarning("Admin assistant refused tool {Tool} for user {UserId} (role {Role})", call.Name,
                access.UserId, AdminRoleLevels.Of(access));
            return new AdminToolCallResult(AssistantToolbox.Error("Công cụ này không có hoặc bạn không có quyền dùng."),
                null, Ran: false);
        }
        try
        {
            var output = await tool.ExecuteAsync(access, DeclaredOnly(call.Arguments, tool.Parameters), ct);
            return new AdminToolCallResult(output.Data, output);
        }
        catch (Exception refused) when (refused is ApiException or ToolArgumentException)
        {
            // A bad code or an order outside the scope: the model reads why and tells the user, the turn goes on.
            return new AdminToolCallResult(AssistantToolbox.Error(refused.Message), null);
        }
    }

    /// <summary>Every briefing tool of the role, run with no arguments (the rule-based answer and the briefing).
    /// </summary>
    public async Task<IReadOnlyList<(string Name, AdminToolResult Output)>> RunBriefingAsync(AdminAccess access,
        CancellationToken ct)
    {
        var outputs = new List<(string, AdminToolResult)>();
        foreach (var tool in For(access).Where(t => t.InBriefing))
            outputs.Add((tool.Name, await tool.ExecuteAsync(access, NoArguments, ct)));
        return outputs;
    }

    private static readonly JsonElement NoArguments = JsonSerializer.SerializeToElement(new { });

    /// <summary>Keeps only the properties the schema declares; anything else the model sent is ignored.</summary>
    public static JsonElement DeclaredOnly(JsonElement arguments, JsonElement schema)
    {
        var declared = schema.TryGetProperty("properties", out var properties) && properties.ValueKind ==
            JsonValueKind.Object ? properties.EnumerateObject().Select(p => p.Name).ToHashSet() : [];
        var kept = arguments.ValueKind == JsonValueKind.Object
            ? arguments.EnumerateObject().Where(p => declared.Contains(p.Name))
                .ToDictionary(p => p.Name, p => p.Value.Clone())
            : [];
        return JsonSerializer.SerializeToElement(kept);
    }
}
