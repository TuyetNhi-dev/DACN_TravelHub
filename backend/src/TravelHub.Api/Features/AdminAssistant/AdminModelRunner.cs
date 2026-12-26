using System.Text.Json;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Assistant;

namespace TravelHub.Api.Features.AdminAssistant;

/// <param name="Evidence">Every tool result the model read, for checking the figures it then wrote.</param>
public sealed record AdminModelOutcome(string Text, IReadOnlyList<AdminCardDto> Cards, IReadOnlyList<string> ToolsUsed,
    IReadOnlyList<JsonElement> Evidence);

/// <summary>
/// The tool loop shared by the chat and the drafts: up to <see cref="AdminAssistantRules.MaxToolRounds"/> rounds,
/// only the tools of the role (optionally narrowed to <c>only</c>), every call checked again by the registry. Returns
/// null when the model is missing, fails or runs out of time, so the caller answers by rules.
/// </summary>
public sealed class AdminModelRunner(IAiProvider provider, AdminToolRegistry registry,
    ILogger<AdminModelRunner> logger, TimeSpan? timeout = null)
{
    private readonly TimeSpan deadlineAfter = timeout ?? AdminAssistantRules.Timeout;

    public bool IsConfigured => provider.IsConfigured;

    public async Task<AdminModelOutcome?> TryRunAsync(AdminAccess access, string prompt, IReadOnlyList<AiMessage> start,
        IReadOnlySet<string>? only, CancellationToken ct)
    {
        if (!provider.IsConfigured) return null;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(deadlineAfter);
        try
        {
            return await RunAsync(access, prompt, start, only, deadline.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning("Admin assistant timed out after {Seconds}s; answering by rules.",
                deadlineAfter.TotalSeconds);
        }
        catch (AiProviderException error)
        {
            logger.LogWarning("Admin assistant provider failed: {Reason}; answering by rules.", error.Message);
        }
        return null;
    }

    private async Task<AdminModelOutcome> RunAsync(AdminAccess access, string prompt, IReadOnlyList<AiMessage> start,
        IReadOnlySet<string>? only, CancellationToken ct)
    {
        var tools = registry.Definitions(access).Where(t => only is null || only.Contains(t.Name)).ToList();
        var messages = start.ToList();
        var run = new Run();
        for (var round = 0; round < AdminAssistantRules.MaxToolRounds; round++)
        {
            var turn = await provider.CompleteAsync(new AiRequest(prompt, messages, tools), ct);
            messages.Add(new AiModelMessage(turn));
            if (turn.ToolCalls.Count == 0) return run.Outcome(turn.Text);
            foreach (var (call, index) in turn.ToolCalls.Select((call, index) => (call, index)))
            {
                var allowed = only is null || only.Contains(call.Name);
                var result = index >= AdminAssistantRules.MaxToolCallsPerRound
                    ? AssistantToolbox.Error("Quá nhiều lời gọi công cụ trong một lượt.")
                    : allowed ? run.Record(call.Name, await registry.ExecuteAsync(access, call, ct))
                    : AssistantToolbox.Error("Công cụ này không dùng được ở đây.");
                messages.Add(new AiToolResultMessage(call, result));
            }
        }
        var final = await provider.CompleteAsync(new AiRequest(prompt, messages, []), ct);
        return run.Outcome(final.Text);
    }

    private sealed class Run
    {
        private readonly List<AdminCardDto> cards = [];
        private readonly List<string> used = [];
        private readonly List<JsonElement> evidence = [];

        public JsonElement Record(string name, AdminToolCallResult result)
        {
            // A lookup that ran and found nothing is still a lookup: callers check that one really happened.
            if (result.Ran) used.Add(name);
            if (result.Output is { } output)
            {
                evidence.Add(output.Data);
                cards.AddRange(output.Cards.Where(card => cards.All(c => c.Url != card.Url)));
            }
            return result.Result;
        }

        public AdminModelOutcome Outcome(string text) => new(text, cards, used, evidence);
    }
}
