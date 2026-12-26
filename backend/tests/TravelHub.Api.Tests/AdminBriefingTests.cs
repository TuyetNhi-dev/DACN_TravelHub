using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Admin.Bookings;
using TravelHub.Api.Features.Admin.Departures;
using TravelHub.Api.Features.AdminAssistant;
using TravelHub.Api.Features.Assistant;

namespace TravelHub.Api.Tests;

/// <summary>
/// "Bản tin hôm nay": rules decide what needs doing and how urgent it is; the model only phrases a summary over the
/// rule-built list, and without it the list still comes back with a rule summary.
/// </summary>
public sealed class AdminBriefingTests
{
    private static readonly DateOnly Today = AssistantFakes.Today;
    private static readonly DateTime Now = Today.ToDateTime(new TimeOnly(3, 0), DateTimeKind.Utc);
    private static readonly ScopeSet Branch1 = new(false, new HashSet<ulong> { 1 });
    private static readonly AdminAccess Staff = new(10, false, Branch1, ScopeSet.None);
    private static readonly AdminAccess Manager = new(11, false, Branch1, Branch1);

    private static DepartureCutOffRow CutOff(string id, int daysAhead, int closeDays, string status = "open") =>
        new(id, "T" + id, "Tour " + id, Today.AddDays(daysAhead), status, closeDays, 20, 5);

    [Fact]
    public void A_departure_past_its_cut_off_and_not_closed_is_urgent_and_one_closing_soon_is_a_reminder()
    {
        var tasks = BriefingRules.DepartureTasks([CutOff("1", 2, 2), CutOff("2", 4, 2), CutOff("3", 2, 2, "guaranteed"),
            CutOff("4", 9, 2)], [], Today);

        Assert.Equal(["1", "3", "2"], tasks.Select(t => t.Card.Url.Split('/')[3]));
        Assert.All(tasks.Take(2), t => Assert.Equal(BriefingPriority.High, t.Priority));
        Assert.Contains("Chốt danh sách", tasks[0].Reason);
        Assert.Equal(BriefingPriority.Low, tasks[2].Priority);
        Assert.Contains("15 chỗ", tasks[2].Reason);
    }

    [Fact]
    public void A_departure_under_its_minimum_is_high_when_it_leaves_within_three_days()
    {
        UnderMinimumDepartureDto Under(string id, int daysAhead) =>
            new(id, "9", "T" + id, "Tour " + id, Today.AddDays(daysAhead), "CN1", "open", 3, 10, 20);
        var tasks = BriefingRules.DepartureTasks([], [Under("5", 2), Under("6", 6)], Today);

        Assert.Equal([BriefingPriority.High, BriefingPriority.Medium], tasks.Select(t => t.Priority));
        Assert.Contains("3/10", tasks[0].Reason);
        Assert.Equal(AdminCardKinds.Departure, tasks[0].Card.Kind);
    }

    [Fact]
    public void Refunds_waiting_too_long_needing_a_second_person_or_failed_and_not_retried_are_listed()
    {
        RefundQueueItemDto Refund(string id, string status, int daysOld, bool second = false, string? retried = null) =>
            new(id, "B" + id, "SH" + id, "tour", "Khách", 100_000, status, null, Now.AddDays(-daysOld), "vnpay", null,
                "CN1", true, RetriedById: retried, NeedsSecondApprover: second);
        var tasks = BriefingRules.RefundTasks([Refund("1", "pending", 5), Refund("2", "pending", 0, second: true),
            Refund("3", "failed", 1), Refund("4", "failed", 1, retried: "9"), Refund("5", "succeeded", 9),
            Refund("6", "pending", 1)], Now);

        Assert.Equal(["SH1", "SH3", "SH2"], tasks.Select(t => t.Title.Split(' ')[^1]));
        Assert.Equal(BriefingPriority.Medium, tasks[2].Priority);
        Assert.Contains("người thứ hai", tasks[2].Reason);
        Assert.Equal("/admin/bookings/B1", tasks[0].Card.Url);
    }

    [Fact]
    public void A_partner_order_waiting_two_days_is_high()
    {
        var tasks = BriefingRules.PartnerTasks([new PartnerOverdueRow("7", "SH7", "hotel", Now.AddHours(-50)),
            new PartnerOverdueRow("8", "SH8", "flight", Now.AddHours(-30))], Now);

        Assert.Equal([BriefingPriority.High, BriefingPriority.Medium], tasks.Select(t => t.Priority));
        Assert.Contains("50 giờ", tasks[0].Reason);
    }

    [Fact]
    public async Task Without_gemini_the_briefing_is_the_rule_list_of_the_role_sorted_by_priority()
    {
        var registry = Registry(out var managerTool);
        var model = new ScriptedProvider([], configured: false);
        var briefing = await Briefing(model, registry).BuildAsync(Manager, CancellationToken.None);

        Assert.False(briefing.UsedAi);
        Assert.Equal(["Việc gấp", "Việc thường"], briefing.Tasks.Select(t => t.Title));
        Assert.Contains("2 việc", briefing.Summary);
        Assert.Single(managerTool.Calls);

        var forStaff = await Briefing(model, registry).BuildAsync(Staff, CancellationToken.None);
        Assert.Equal(["Việc thường"], forStaff.Tasks.Select(t => t.Title));
        Assert.Single(managerTool.Calls);
    }

    [Fact]
    public async Task With_gemini_the_model_only_phrases_the_summary_and_gets_no_tools()
    {
        var model = new ScriptedProvider([AssistantFakes.Returns(AssistantFakes.Text("Ưu tiên xử lý việc gấp."))]);
        var briefing = await Briefing(model, Registry(out _)).BuildAsync(Manager, CancellationToken.None);

        Assert.True(briefing.UsedAi);
        Assert.Equal("Ưu tiên xử lý việc gấp.", briefing.Summary);
        Assert.Equal(2, briefing.Tasks.Count);
        Assert.Empty(model.Requests[0].Tools);
    }

    [Fact]
    public async Task A_failing_model_leaves_the_rule_summary()
    {
        var model = new ScriptedProvider([(_, _) => throw new AiProviderException("quota")]);
        var briefing = await Briefing(model, Registry(out _)).BuildAsync(Manager, CancellationToken.None);

        Assert.False(briefing.UsedAi);
        Assert.Contains("2 việc", briefing.Summary);
    }

    [Fact]
    public async Task A_tool_refusing_its_input_answers_the_model_with_an_error_instead_of_breaking_the_turn()
    {
        var registry = new AdminToolRegistry([new ThrowingTool()], NullLogger<AdminToolRegistry>.Instance);
        var result = await registry.ExecuteAsync(Staff, AssistantFakes.Call("throwing_tool", new { }),
            CancellationToken.None);

        Assert.Equal("Không tìm thấy đơn.", result.Result.GetProperty("error").GetString());
        Assert.Null(result.Output);
    }

    private static AdminToolRegistry Registry(out TaskTool managerTool)
    {
        managerTool = new TaskTool("manager_tasks", AdminRoleLevel.Manager,
            new AdminBriefingTask(BriefingPriority.High, "Việc gấp", "Lý do", Card("1")));
        var staffTool = new TaskTool("staff_tasks", AdminRoleLevel.Staff,
            new AdminBriefingTask(BriefingPriority.Medium, "Việc thường", "Lý do", Card("2")));
        return new AdminToolRegistry([staffTool, managerTool], NullLogger<AdminToolRegistry>.Instance);
    }

    private static AdminCardDto Card(string id) => new(AdminCardKinds.Booking, "Đơn " + id, "/admin/bookings/" + id);

    private static AdminBriefingService Briefing(IAiProvider model, AdminToolRegistry registry) =>
        new(model, registry, AssistantFakes.Clock(), NullLogger<AdminBriefingService>.Instance);
}

/// <summary>A briefing tool that always reports the same task.</summary>
internal sealed class TaskTool(string name, AdminRoleLevel minimumRole, AdminBriefingTask task) : IAdminTool
{
    public List<AdminAccess> Calls { get; } = [];
    public string Name => name;
    public string Description => name;
    public AdminRoleLevel MinimumRole => minimumRole;
    public bool InBriefing => true;
    public JsonElement Parameters { get; } = JsonSerializer.SerializeToElement(new { type = "object" });

    public Task<AdminToolResult> ExecuteAsync(AdminAccess access, JsonElement arguments, CancellationToken ct)
    {
        Calls.Add(access);
        return Task.FromResult(new AdminToolResult(JsonSerializer.SerializeToElement(new { }), [task.Card],
            name + ": 1 việc", [task]));
    }
}

internal sealed class ThrowingTool : IAdminTool
{
    public string Name => "throwing_tool";
    public string Description => Name;
    public AdminRoleLevel MinimumRole => AdminRoleLevel.Staff;
    public bool InBriefing => false;
    public JsonElement Parameters { get; } = JsonSerializer.SerializeToElement(new { type = "object" });

    public Task<AdminToolResult> ExecuteAsync(AdminAccess access, JsonElement arguments, CancellationToken ct) =>
        throw ApiException.NotFound("Không tìm thấy đơn.");
}
