using System.Diagnostics;
using System.Text.Json;
using TravelHub.Api.Common.Time;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.AdminAssistant.Tools;
using TravelHub.Api.Features.Assistant;

namespace TravelHub.Api.Features.AdminAssistant;

public sealed record AdminReviewDto(DateOnly From, DateOnly To, string Summary, IReadOnlyList<AuditFinding> Findings,
    bool UsedAi);

/// <summary>
/// The model reads the rule findings (no tools) and writes a short summary. A summary that accuses someone or quotes
/// a number the findings do not hold is dropped for the rule summary.
/// </summary>
public sealed class AuditReviewSummariser(AdminModelRunner runner, VietnamClock clock,
    ILogger<AuditReviewSummariser> logger)
{
    private static readonly IReadOnlySet<string> NoTools = new HashSet<string>();

    public async Task<(string Summary, bool UsedAi)> SummariseAsync(AdminAccess access,
        IReadOnlyList<AuditFinding> findings, CancellationToken ct)
    {
        if (findings.Count == 0) return (AuditReviewRules.Summary(findings), false);
        var data = JsonSerializer.SerializeToElement(findings.Select(f => new { f.Severity, f.Title, f.Explanation,
            f.Evidence }), AdminToolSchemas.JsonOptions);
        var outcome = await runner.TryRunAsync(access, AdminAssistantRules.ReviewPrompt(clock.Today),
            [new AiUserMessage(data.GetRawText())], NoTools, ct);
        var text = outcome?.Text ?? "";
        if (string.IsNullOrWhiteSpace(text)) return (AuditReviewRules.Summary(findings), false);
        if (AuditReviewRules.Accuses(text) || DraftVerification.Unverified(text, [data], [clock.Today]).Count > 0)
        {
            logger.LogWarning("Audit review summary discarded: it accused or quoted figures not in the findings.");
            return (AuditReviewRules.Summary(findings), false);
        }
        return (AssistantRules.PlainText(text), true);
    }
}

/// <summary>Findings by rules over the last N days. Kept apart from the summariser so the audit tool, which the
/// model runner offers, does not depend on the runner itself.</summary>
public sealed class AuditReviewFinder(AuditReviewRepository repository, VietnamClock clock)
{
    public async Task<IReadOnlyList<AuditFinding>> FindAsync(int days, CancellationToken ct)
    {
        var from = VietnamClock.StartOfDayUtc(clock.Today.AddDays(1 - days));
        return AuditReviewRules.Find(await repository.LoadAsync(from, ct));
    }
}

/// <summary>"Rà soát" (admins only): findings by rules over the last N days, then the summary.</summary>
public sealed class AuditReviewService(AuditReviewFinder finder, AuditReviewSummariser summariser,
    VietnamClock clock, ILogger<AuditReviewService> logger)
{
    public async Task<AdminReviewDto> BuildAsync(AdminAccess access, int? days, CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var span = Math.Clamp(days ?? AuditReviewRules.DefaultDays, 1, AuditReviewRules.MaxDays);
        var findings = await finder.FindAsync(span, ct);
        var (summary, usedAi) = await summariser.SummariseAsync(access, findings, ct);
        logger.LogInformation("Audit review: {Days} days, {Count} findings, ai {UsedAi}, {Ms} ms", span, findings.Count,
            usedAi, watch.ElapsedMilliseconds);
        return new AdminReviewDto(clock.Today.AddDays(1 - span), clock.Today, summary, findings, usedAi);
    }
}
