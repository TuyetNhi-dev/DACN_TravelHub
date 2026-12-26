using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.AdminAssistant;
using TravelHub.Api.Features.Assistant;

namespace TravelHub.Api.Tests;

/// <summary>
/// "Rà soát": SQL rows in, findings out by fixed rules (refunds above the fee table per creator, edits of price or
/// meeting point on paid departures, bursts of cancellations, work outside hours, account and role changes, repeated
/// free date changes). Wording asks for a review and never accuses; the model only summarises the findings.
/// </summary>
public sealed class AuditReviewTests
{
    // 03:00 UTC = 10:00 in Vietnam, inside working hours.
    private static readonly DateTime Noon = new(2026, 12, 5, 3, 0, 0, DateTimeKind.Utc);
    private static readonly AdminAccess Admin = new(1, true, ScopeSet.Everything, ScopeSet.Everything);

    private static AuditLine Line(ulong id, ulong actor, string action, DateTime at, string? changes = null,
        bool paidDeparture = false) =>
        new(id, actor, "NV " + actor, action, "booking", id.ToString(), "Dòng " + id, changes, at, paidDeparture);

    private static AuditReviewInput Input(IReadOnlyList<AuditLine>? lines = null,
        IReadOnlyList<RefundReviewRow>? refunds = null, IReadOnlyList<DateChangeReviewRow>? dateChanges = null) =>
        new(lines ?? [], refunds ?? [], dateChanges ?? []);

    [Fact]
    public void Refunds_far_above_the_fee_table_are_grouped_by_their_creator()
    {
        RefundReviewRow Refund(ulong id, ulong creator, decimal amount, decimal? policy) =>
            new(id, (id + 100).ToString(), "SH" + id, amount, policy, creator, "NV " + creator, Noon);
        var findings = AuditReviewRules.Find(Input(refunds: [Refund(1, 7, 3_000_000, 1_000_000),
            Refund(2, 7, 2_000_000, null), Refund(3, 8, 1_050_000, 1_000_000), Refund(4, 9, 900_000, 1_000_000)]));

        var refund = Assert.Single(findings, f => f.Kind == AuditFindingKinds.RefundAbovePolicy);
        Assert.Contains("NV 7", refund.Title);
        Assert.Equal(2, refund.Evidence.Count);
        Assert.Contains("cần xem xét", refund.Explanation);
    }

    [Fact]
    public void A_burst_of_cancellations_by_one_person_is_found_but_the_same_count_spread_out_is_not()
    {
        var burst = Enumerable.Range(0, 5).Select(i => Line((ulong)i + 1, 7, "booking.cancel", Noon.AddMinutes(i * 10)));
        var spread = Enumerable.Range(0, 5).Select(i => Line((ulong)i + 20, 8, "booking.cancel", Noon.AddHours(i * 3)));
        var findings = AuditReviewRules.Find(Input([.. burst, .. spread]));

        var cancel = Assert.Single(findings, f => f.Kind == AuditFindingKinds.MassCancel);
        Assert.Contains("NV 7", cancel.Title);
        Assert.Equal(5, cancel.Evidence.Count);
    }

    [Fact]
    public void Work_outside_hours_is_counted_in_vietnam_time()
    {
        // 16:00 UTC = 23:00 in Vietnam; 01:00 UTC = 08:00 in Vietnam.
        var night = new DateTime(2026, 12, 5, 16, 0, 0, DateTimeKind.Utc);
        var findings = AuditReviewRules.Find(Input([Line(1, 7, "booking.confirm", night),
            Line(2, 7, "booking.confirm", new DateTime(2026, 12, 5, 1, 0, 0, DateTimeKind.Utc))]));

        var late = Assert.Single(findings, f => f.Kind == AuditFindingKinds.AfterHours);
        var evidence = Assert.Single(late.Evidence);
        Assert.Contains("23:00", evidence.At);
    }

    [Fact]
    public void Price_or_meeting_edits_count_only_on_departures_with_paid_customers()
    {
        var findings = AuditReviewRules.Find(Input([
            Line(1, 7, "departure.update", Noon, """{"adultPrice": ["1000000", "1200000"]}""", paidDeparture: true),
            Line(2, 7, "departure.update", Noon, """{"meetingPoint": [null, "Bến xe"]}""", paidDeparture: false),
            Line(3, 7, "departure.update", Noon, """{"capacity": ["20", "25"]}""", paidDeparture: true)]));

        var edit = Assert.Single(findings, f => f.Kind == AuditFindingKinds.PaidDepartureEdit);
        Assert.Equal("Dòng 1", Assert.Single(edit.Evidence).Text);
        Assert.Equal(BriefingPriority.Medium, edit.Severity);
    }

    [Fact]
    public void Account_and_role_changes_and_repeated_free_date_changes_are_listed()
    {
        DateChangeReviewRow Change(ulong id, ulong by) => new(id, id.ToString(), "SH" + id, by, "NV " + by, Noon);
        var findings = AuditReviewRules.Find(Input([Line(1, 7, "user.lock", Noon), Line(2, 7, "staff.assign", Noon)],
            dateChanges: [Change(1, 8), Change(2, 8), Change(3, 8), Change(4, 9)]));

        Assert.Equal(2, Assert.Single(findings, f => f.Kind == AuditFindingKinds.AccountChange).Evidence.Count);
        var free = Assert.Single(findings, f => f.Kind == AuditFindingKinds.FreeDateChanges);
        Assert.Contains("NV 8", free.Title);
    }

    [Fact]
    public void No_finding_ever_accuses_anyone()
    {
        var refunds = new[] { new RefundReviewRow(1, "101", "SH1", 9_000_000, 1_000_000, 7, "NV 7", Noon) };
        var lines = Enumerable.Range(0, 6).Select(i => Line((ulong)i, 7, "booking.cancel", Noon.AddMinutes(i)));
        var findings = AuditReviewRules.Find(Input([.. lines], refunds));

        Assert.NotEmpty(findings);
        Assert.All(findings, f => Assert.DoesNotContain(AuditReviewRules.AccusingWords,
            word => (f.Title + f.Explanation).Contains(word, StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public async Task A_model_summary_that_accuses_or_invents_numbers_is_replaced_by_the_rule_summary()
    {
        var findings = AuditReviewRules.Find(Input(refunds:
            [new RefundReviewRow(1, "101", "SH1", 9_000_000, 1_000_000, 7, "NV 7", Noon)]));
        var accusing = new ScriptedProvider([AssistantFakes.Returns(AssistantFakes.Text("NV 7 gian lận hoàn tiền."))]);
        var invented = new ScriptedProvider([AssistantFakes.Returns(AssistantFakes.Text("Có 12.000.000 ₫ cần xem xét."))]);
        var fair = new ScriptedProvider([AssistantFakes.Returns(AssistantFakes.Text("Một khoản hoàn cần xem xét."))]);

        Assert.False((await Summarise(accusing, findings)).UsedAi);
        Assert.False((await Summarise(invented, findings)).UsedAi);
        var ok = await Summarise(fair, findings);
        Assert.True(ok.UsedAi);
        Assert.Empty(fair.Requests[0].Tools);
    }

    private static Task<(string Summary, bool UsedAi)> Summarise(IAiProvider model, IReadOnlyList<AuditFinding> found)
    {
        var registry = new AdminToolRegistry([], NullLogger<AdminToolRegistry>.Instance);
        var runner = new AdminModelRunner(model, registry, NullLogger<AdminModelRunner>.Instance);
        return new AuditReviewSummariser(runner, AssistantFakes.Clock(), NullLogger<AuditReviewSummariser>.Instance)
            .SummariseAsync(Admin, found, CancellationToken.None);
    }
}
