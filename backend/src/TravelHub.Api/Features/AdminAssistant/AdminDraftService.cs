using System.Diagnostics;
using System.Text.Json;
using TravelHub.Api.Common.Time;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.AdminAssistant.Tools;
using TravelHub.Api.Features.Assistant;
using TravelHub.Api.Features.ServiceRequests;

namespace TravelHub.Api.Features.AdminAssistant;

/// <param name="UsedAi">False when the draft was built by rules (no model, failure, or a figure not from the tools).
/// </param>
public sealed record AdminDraftDto(string Draft, bool UsedAi);

/// <summary>
/// "Soạn nháp bằng AI" for staff. Only a draft comes back: nothing is sent, saved or changed. A model draft quoting
/// an amount or date the tools did not return is discarded for the rule draft built from the same system data.
/// </summary>
public sealed class AdminDraftService(AdminModelRunner runner, TourOptionsTool tourOptions, VietnamClock clock,
    ILogger<AdminDraftService> logger)
{
    private static readonly IReadOnlySet<string> RequestTools = new HashSet<string> { "tour_options" };
    private static readonly IReadOnlySet<string> NoTools = new HashSet<string>();

    public async Task<AdminDraftDto> ServiceRequestAsync(AdminAccess access, ServiceRequestDetailDto request,
        CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var today = clock.Today;
        var outcome = await runner.TryRunAsync(access, AdminDraftRules.ServiceRequestPrompt(today),
            [new AiUserMessage(AdminDraftRules.RequestMessage(request))], RequestTools, ct);
        var draft = Checked(outcome, [], AdminDraftRules.RequestDates(request).Append(today));
        if (draft is null)
        {
            var query = AdminDraftRules.OptionQuery(request);
            var options = query is null ? null : await tourOptions.FindAsync(query, ct);
            draft = new AdminDraftDto(AdminDraftRules.ServiceRequestReply(request, options), false);
        }
        Log("service_request", outcome, draft, watch);
        return draft;
    }

    public async Task<AdminDraftDto> BookingAsync(AdminAccess access, BookingFacts facts, CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var data = JsonSerializer.SerializeToElement(facts, AdminToolSchemas.JsonOptions);
        var outcome = await runner.TryRunAsync(access, AdminDraftRules.BookingPrompt(clock.Today),
            [new AiUserMessage(data.GetRawText())], NoTools, ct);
        var draft = Checked(outcome, [data], [clock.Today])
            ?? new AdminDraftDto(AdminDraftRules.BookingSummary(facts), false);
        Log("booking", outcome, draft, watch);
        return draft;
    }

    private AdminDraftDto? Checked(AdminModelOutcome? outcome, IReadOnlyList<JsonElement> given,
        IEnumerable<DateOnly> allowedDates)
    {
        if (outcome is null || string.IsNullOrWhiteSpace(outcome.Text)) return null;
        var unverified = DraftVerification.Unverified(outcome.Text, outcome.Evidence.Concat(given), allowedDates);
        if (unverified.Count == 0) return new AdminDraftDto(AssistantRules.PlainText(outcome.Text), true);
        logger.LogWarning("Admin draft discarded: {Count} figures not found in the tool results.", unverified.Count);
        return null;
    }

    private void Log(string kind, AdminModelOutcome? outcome, AdminDraftDto draft, Stopwatch watch) =>
        logger.LogInformation("Admin draft {Kind}: tools {Tools}, ai {UsedAi}, {Ms} ms", kind,
            string.Join(",", outcome?.ToolsUsed ?? []), draft.UsedAi, watch.ElapsedMilliseconds);
}
