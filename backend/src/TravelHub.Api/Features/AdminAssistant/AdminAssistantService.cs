using System.Diagnostics;
using System.Text.Json;
using TravelHub.Api.Common.Time;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.AdminAssistant.Tools;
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
        var messages = new List<AiMessage>(chat.History) { new AiUserMessage(chat.Message) };
        var codes = AdminAssistantRules.BookingCodes(chat.Message);
        var outcome = await runner.TryRunAsync(access, prompt, messages, null, ct);
        if (outcome is not null && codes.Count > 0 && !LookedUp(outcome))
        {
            // Asked about an order but answered without looking it up: ask once more, then look it up ourselves.
            var again = await runner.TryRunAsync(access, AdminAssistantRules.MustLookUpPrompt(prompt, codes), messages,
                null, ct);
            outcome = again is not null && LookedUp(again) ? again : null;
        }
        var farePlan = FarePlanAnswerRules.Arguments(chat.Message);
        var reply = outcome is not null ? Reply(outcome)
            : codes.Count > 0 ? await LookupAnswerAsync(access, codes, ct)
            : farePlan is not null ? await FarePlanAnswerAsync(access, farePlan, ct)
            : await FallbackAsync(access, ct);
        logger.LogInformation("Admin assistant turn: role {Role}, tools {Tools}, ai {UsedAi}, {Ms} ms",
            AdminRoleLevels.Of(access), string.Join(",", reply.ToolsUsed), reply.UsedAi, watch.ElapsedMilliseconds);
        return reply;
    }

    private static bool LookedUp(AdminModelOutcome outcome) => outcome.ToolsUsed.Contains(BookingLookupTool.ToolName);

    /// <summary>The rule answer for order codes: a real lookup per code (role and scope checked by the registry).
    /// </summary>
    private async Task<AdminAssistantReplyDto> LookupAnswerAsync(AdminAccess access, IReadOnlyList<string> codes,
        CancellationToken ct)
    {
        var lines = new List<string> { AdminAssistantRules.LookupHeader };
        var cards = new List<AdminCardDto>();
        var ran = false;
        foreach (var code in codes.Take(AdminAssistantRules.MaxToolCallsPerRound))
        {
            var call = new AiToolCall(BookingLookupTool.ToolName, JsonSerializer.SerializeToElement(new { code }), null);
            var result = await registry.ExecuteAsync(access, call, ct);
            ran |= result.Ran;
            if (result.Output is { } output
                && output.Data.Deserialize<BookingFacts>(AdminToolSchemas.JsonOptions) is { } facts)
            {
                lines.Add(AdminDraftRules.BookingSummary(facts));
                cards.AddRange(output.Cards);
            }
            else lines.Add("- " + result.Result.GetProperty("error").GetString());
        }
        return new AdminAssistantReplyDto(string.Join("\n", lines), cards.Take(AdminAssistantRules.MaxCards).ToList(),
            false)
        {
            ToolsUsed = ran ? [BookingLookupTool.ToolName] : [],
        };
    }

    /// <summary>The rule answer for one named departure (role and scope checked by the registry, like a model call).
    /// </summary>
    private async Task<AdminAssistantReplyDto> FarePlanAnswerAsync(AdminAccess access, object arguments,
        CancellationToken ct)
    {
        var call = new AiToolCall(DepartureFarePlanTool.ToolName, JsonSerializer.SerializeToElement(arguments), null);
        var result = await registry.ExecuteAsync(access, call, ct);
        IReadOnlyList<string> lines = result.Output is { } output ? FarePlanAnswerRules.Lines(output.Data)
            : [result.Result.TryGetProperty("error", out var error) ? error.GetString()!
                : AdminAssistantRules.NothingToSay];
        var cards = result.Output?.Cards.Take(AdminAssistantRules.MaxCards).ToList() ?? [];
        return new AdminAssistantReplyDto(FarePlanAnswerRules.Header + "\n" + string.Join("\n", lines), cards, false)
        {
            ToolsUsed = result.Ran ? [DepartureFarePlanTool.ToolName] : [],
        };
    }

    private static AdminAssistantReplyDto Reply(AdminModelOutcome outcome) =>
        new(string.IsNullOrWhiteSpace(outcome.Text) ? AdminAssistantRules.NothingToSay
            : AssistantRules.PlainText(outcome.Text), outcome.Cards.Take(AdminAssistantRules.MaxCards).ToList(), true)
        {
            ToolsUsed = outcome.ToolsUsed,
        };

    /// <summary>The rule-based answer: every briefing tool of the role, run with no arguments, one line each.</summary>
    public async Task<AdminAssistantReplyDto> FallbackAsync(AdminAccess access, CancellationToken ct)
    {
        var outputs = await registry.RunBriefingAsync(access, ct);
        if (outputs.Count == 0) return new AdminAssistantReplyDto(AdminAssistantRules.NothingToSay, [], false);
        var text = AdminAssistantRules.FallbackHeader + "\n"
            + string.Join("\n", outputs.Select(o => "- " + o.Output.Summary));
        var cards = outputs.SelectMany(o => o.Output.Cards).DistinctBy(card => card.Url)
            .Take(AdminAssistantRules.MaxCards).ToList();
        return new AdminAssistantReplyDto(text, cards, false) { ToolsUsed = outputs.Select(o => o.Name).ToList() };
    }
}
