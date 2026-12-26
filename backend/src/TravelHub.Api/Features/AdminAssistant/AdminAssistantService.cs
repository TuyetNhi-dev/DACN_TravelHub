using System.Diagnostics;
using TravelHub.Api.Common.Time;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Assistant;

namespace TravelHub.Api.Features.AdminAssistant;

/// <summary>
/// One turn of the back-office assistant for an operator whose <see cref="AdminAccess"/> was read from the session.
/// The model sees only the tools of the role; without a model (no key, failure, timeout) the answer is built by
/// rules from the briefing tools, so the page never breaks. Logs counts and timings, never the text.
/// </summary>
public sealed class AdminAssistantService(IAiProvider provider, AdminToolRegistry registry, VietnamClock clock,
    ILogger<AdminAssistantService> logger, TimeSpan? timeout = null)
{
    private readonly TimeSpan deadlineAfter = timeout ?? AdminAssistantRules.Timeout;

    public async Task<AdminAssistantReplyDto> ChatAsync(AdminAccess access, AdminAssistantRequest request,
        CancellationToken ct)
    {
        var chat = AssistantRules.Validate(new AssistantChatRequest(request.Message, request.History));
        var watch = Stopwatch.StartNew();
        var reply = provider.IsConfigured ? await TryModelAsync(access, chat, ct) : null;
        reply ??= await FallbackAsync(access, ct);
        logger.LogInformation("Admin assistant turn: role {Role}, tools {Tools}, ai {UsedAi}, {Ms} ms",
            AdminRoleLevels.Of(access), string.Join(",", reply.ToolsUsed), reply.UsedAi, watch.ElapsedMilliseconds);
        return reply;
    }

    private async Task<AdminAssistantReplyDto?> TryModelAsync(AdminAccess access, ValidChat chat, CancellationToken ct)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(deadlineAfter);
        try
        {
            return await RunModelAsync(access, chat, deadline.Token);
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

    private async Task<AdminAssistantReplyDto> RunModelAsync(AdminAccess access, ValidChat chat, CancellationToken ct)
    {
        var prompt = AdminAssistantRules.SystemPrompt(AdminRoleLevels.Of(access), clock.Today);
        var tools = registry.Definitions(access);
        var messages = new List<AiMessage>(chat.History) { new AiUserMessage(chat.Message) };
        var cards = new List<AdminCardDto>();
        var used = new List<string>();
        for (var round = 0; round < AdminAssistantRules.MaxToolRounds; round++)
        {
            var turn = await provider.CompleteAsync(new AiRequest(prompt, messages, tools), ct);
            messages.Add(new AiModelMessage(turn));
            if (turn.ToolCalls.Count == 0) return Reply(turn.Text, cards, used);
            foreach (var (call, index) in turn.ToolCalls.Select((call, index) => (call, index)))
                messages.Add(new AiToolResultMessage(call, await RunCallAsync(access, call, index, cards, used, ct)));
        }
        var final = await provider.CompleteAsync(new AiRequest(prompt, messages, []), ct);
        return Reply(final.Text, cards, used);
    }

    private async Task<System.Text.Json.JsonElement> RunCallAsync(AdminAccess access, AiToolCall call, int index,
        List<AdminCardDto> cards, List<string> used, CancellationToken ct)
    {
        if (index >= AdminAssistantRules.MaxToolCallsPerRound)
            return AssistantToolbox.Error("Quá nhiều lời gọi công cụ trong một lượt.");
        var result = await registry.ExecuteAsync(access, call, ct);
        if (result.Output is { } output)
        {
            used.Add(call.Name);
            cards.AddRange(output.Cards.Where(card => cards.All(c => c.Url != card.Url)));
        }
        return result.Result;
    }

    private static AdminAssistantReplyDto Reply(string text, List<AdminCardDto> cards, List<string> used) =>
        new(string.IsNullOrWhiteSpace(text) ? AdminAssistantRules.NothingToSay : AssistantRules.PlainText(text),
            cards, true) { ToolsUsed = used };

    /// <summary>The rule-based answer: every briefing tool of the role, run with no arguments, one line each.</summary>
    public async Task<AdminAssistantReplyDto> FallbackAsync(AdminAccess access, CancellationToken ct)
    {
        var outputs = new List<(string Name, AdminToolResult Output)>();
        foreach (var tool in registry.For(access).Where(t => t.InBriefing))
            outputs.Add((tool.Name, await tool.ExecuteAsync(access, System.Text.Json.JsonSerializer.SerializeToElement(
                new Dictionary<string, object>()), ct)));
        if (outputs.Count == 0) return new AdminAssistantReplyDto(AdminAssistantRules.NothingToSay, [], false);
        var text = AdminAssistantRules.FallbackHeader + "\n"
            + string.Join("\n", outputs.Select(o => "- " + o.Output.Summary));
        var cards = outputs.SelectMany(o => o.Output.Cards).DistinctBy(card => card.Url).ToList();
        return new AdminAssistantReplyDto(text, cards, false) { ToolsUsed = outputs.Select(o => o.Name).ToList() };
    }
}
