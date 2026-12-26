using System.Diagnostics;
using System.Text.Json;
using TravelHub.Api.Common.Time;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.AdminAssistant.Tools;
using TravelHub.Api.Features.Assistant;

namespace TravelHub.Api.Features.AdminAssistant;

/// <param name="Summary">Two or three sentences by the model, or the rule summary without it.</param>
public sealed record AdminBriefingDto(string Summary, IReadOnlyList<AdminBriefingTask> Tasks, bool UsedAi);

/// <summary>
/// "Bản tin hôm nay" on the dashboard. The list and its priorities come from the briefing tools of the role (rules,
/// scoped by the session); the model, when there is one, only writes the summary over that list and gets no tools.
/// </summary>
public sealed class AdminBriefingService(IAiProvider provider, AdminToolRegistry registry, VietnamClock clock,
    ILogger<AdminBriefingService> logger, TimeSpan? timeout = null)
{
    private readonly TimeSpan deadlineAfter = timeout ?? AdminAssistantRules.Timeout;

    public async Task<AdminBriefingDto> BuildAsync(AdminAccess access, CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var outputs = await registry.RunBriefingAsync(access, ct);
        var tasks = BriefingRules.Sorted(outputs.SelectMany(o => o.Output.Tasks ?? []));
        var phrased = provider.IsConfigured && tasks.Count > 0 ? await TrySummaryAsync(access, tasks, ct) : null;
        logger.LogInformation("Admin briefing: role {Role}, tools {Tools}, {Count} tasks, ai {UsedAi}, {Ms} ms",
            AdminRoleLevels.Of(access), string.Join(",", outputs.Select(o => o.Name)), tasks.Count, phrased is not null,
            watch.ElapsedMilliseconds);
        return new AdminBriefingDto(phrased ?? BriefingRules.Summary(tasks), tasks, phrased is not null);
    }

    private async Task<string?> TrySummaryAsync(AdminAccess access, IReadOnlyList<AdminBriefingTask> tasks,
        CancellationToken ct)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(deadlineAfter);
        var list = JsonSerializer.Serialize(tasks.Select(t => new { t.Priority, t.Title, t.Reason }),
            AdminToolSchemas.JsonOptions);
        try
        {
            var turn = await provider.CompleteAsync(new AiRequest(
                AdminAssistantRules.BriefingPrompt(AdminRoleLevels.Of(access), clock.Today),
                [new AiUserMessage(list)], []), deadline.Token);
            return string.IsNullOrWhiteSpace(turn.Text) ? null : AssistantRules.PlainText(turn.Text);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning("Admin briefing summary timed out; using the rule summary.");
        }
        catch (AiProviderException error)
        {
            logger.LogWarning("Admin briefing summary failed: {Reason}; using the rule summary.", error.Message);
        }
        return null;
    }
}
