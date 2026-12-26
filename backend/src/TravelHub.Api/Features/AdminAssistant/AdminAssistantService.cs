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
public sealed class AdminAssistantService(AdminModelRunner runner, AdminToolRegistry registry, VietnamClock clock,
    ILogger<AdminAssistantService> logger)
{
    public async Task<AdminAssistantReplyDto> ChatAsync(AdminAccess access, AdminAssistantRequest request,
        CancellationToken ct)
    {
        var chat = AssistantRules.Validate(new AssistantChatRequest(request.Message, request.History));
        var watch = Stopwatch.StartNew();
        var prompt = AdminAssistantRules.SystemPrompt(AdminRoleLevels.Of(access), clock.Today);
        var outcome = await runner.TryRunAsync(access, prompt,
            new List<AiMessage>(chat.History) { new AiUserMessage(chat.Message) }, null, ct);
        var reply = outcome is null ? await FallbackAsync(access, ct) : Reply(outcome);
        logger.LogInformation("Admin assistant turn: role {Role}, tools {Tools}, ai {UsedAi}, {Ms} ms",
            AdminRoleLevels.Of(access), string.Join(",", reply.ToolsUsed), reply.UsedAi, watch.ElapsedMilliseconds);
        return reply;
    }

    private static AdminAssistantReplyDto Reply(AdminModelOutcome outcome) =>
        new(string.IsNullOrWhiteSpace(outcome.Text) ? AdminAssistantRules.NothingToSay
            : AssistantRules.PlainText(outcome.Text), outcome.Cards, true) { ToolsUsed = outcome.ToolsUsed };

    /// <summary>The rule-based answer: every briefing tool of the role, run with no arguments, one line each.</summary>
    public async Task<AdminAssistantReplyDto> FallbackAsync(AdminAccess access, CancellationToken ct)
    {
        var outputs = await registry.RunBriefingAsync(access, ct);
        if (outputs.Count == 0) return new AdminAssistantReplyDto(AdminAssistantRules.NothingToSay, [], false);
        var text = AdminAssistantRules.FallbackHeader + "\n"
            + string.Join("\n", outputs.Select(o => "- " + o.Output.Summary));
        var cards = outputs.SelectMany(o => o.Output.Cards).DistinctBy(card => card.Url).ToList();
        return new AdminAssistantReplyDto(text, cards, false) { ToolsUsed = outputs.Select(o => o.Name).ToList() };
    }
}
