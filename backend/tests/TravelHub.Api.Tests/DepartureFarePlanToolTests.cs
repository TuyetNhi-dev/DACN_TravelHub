using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.RevenueManagement;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Features.AdminAssistant;
using TravelHub.Api.Features.AdminAssistant.Tools;

namespace TravelHub.Api.Tests;

public sealed class DepartureFarePlanToolTests
{
    private static FarePlanQuery Read(object args) =>
        DepartureFarePlanTool.Read(JsonSerializer.SerializeToElement(args));

    [Fact]
    public void Tour_code_and_date_name_one_departure()
    {
        var query = Read(new { tourCode = " SH-MB-008 ", date = "2027-02-11" });
        Assert.Equal(new FarePlanQuery(null, "SH-MB-008", new DateOnly(2027, 2, 11)), query);
        Assert.True(query.IsLookup);
        Assert.Equal(new DateOnly(2027, 2, 11), Read(new { date = "11/02/2027" }).Date);
        Assert.Equal(1283UL, Read(new { departureId = 1283 }).DepartureId);
        Assert.Equal(1283UL, Read(new { departureId = "1283" }).DepartureId);
    }

    [Fact]
    public void No_arguments_is_the_overview_and_bad_ones_are_refused()
    {
        Assert.False(Read(new { }).IsLookup);
        Assert.False(Read(new { tourCode = "", date = "" }).IsLookup);
        Assert.Equal(400, Assert.Throws<ApiException>(() => Read(new { date = "tháng 2" })).StatusCode);
        Assert.Equal(400, Assert.Throws<ApiException>(() => Read(new { departureId = "abc" })).StatusCode);
    }

    [Fact]
    public async Task An_answer_never_carries_more_than_five_links()
    {
        var tool = new ManyCardsTool();
        var registry = new AdminToolRegistry([tool], NullLogger<AdminToolRegistry>.Instance);
        var model = new ScriptedProvider([
            AssistantFakes.Returns(AssistantFakes.Calls(AssistantFakes.Call(tool.Name, new { }))),
            AssistantFakes.Returns(AssistantFakes.Text("Có 8 lịch.")),
        ]);
        var service = new AdminAssistantService(new AdminModelRunner(model, registry,
            NullLogger<AdminModelRunner>.Instance), registry, AssistantFakes.Clock(),
            NullLogger<AdminAssistantService>.Instance);

        var reply = await service.ChatAsync(Manager, new AdminAssistantRequest("Lịch nào giữ chỗ?", []),
            CancellationToken.None);

        Assert.Equal(AdminAssistantRules.MaxCards, reply.Cards.Count);
        Assert.Equal("/admin/departures/1/du-bao", reply.Cards[0].Url);
    }

    [Fact]
    public void A_question_with_tour_code_and_day_names_the_departure()
    {
        var args = JsonSerializer.SerializeToElement(FarePlanAnswerRules.Arguments(
            "Lịch sh-mb-008 ngày 11/2/2027 phân bổ chỗ theo hạng giá thế nào?"));
        Assert.Equal("SH-MB-008", args.GetProperty("tourCode").GetString());
        Assert.Equal("2027-02-11", args.GetProperty("date").GetString());
        Assert.Null(FarePlanAnswerRules.Arguments("Lịch SH-MB-008 phân bổ thế nào?"));
        Assert.Null(FarePlanAnswerRules.Arguments("Lịch SH-MB-008 ngày 31/02/2027?"));
    }

    [Fact]
    public async Task Without_a_model_the_named_departure_is_answered_by_rules()
    {
        var tool = new NamedPlanTool();
        var registry = new AdminToolRegistry([tool], NullLogger<AdminToolRegistry>.Instance);
        var model = new ScriptedProvider([], configured: false);
        var service = new AdminAssistantService(new AdminModelRunner(model, registry,
            NullLogger<AdminModelRunner>.Instance), registry, AssistantFakes.Clock(),
            NullLogger<AdminAssistantService>.Instance);

        var reply = await service.ChatAsync(Manager, new AdminAssistantRequest(
            "Lịch SH-MB-008 ngày 11/02/2027 phân bổ chỗ theo hạng giá thế nào?", []), CancellationToken.None);

        Assert.False(reply.UsedAi);
        Assert.Equal("SH-MB-008", tool.Arguments!.Value.GetProperty("tourCode").GetString());
        Assert.Contains("Lịch SH-MB-008 ngày 11/02/2027: còn 12 chỗ.", reply.Reply);
        Assert.Contains("- Siêu tiết kiệm: ", reply.Reply);
        Assert.Contains("đã đóng (chạm giới hạn)", reply.Reply);
        Assert.Single(reply.Cards);
    }

    private sealed class NamedPlanTool : IAdminTool
    {
        public JsonElement? Arguments { get; private set; }
        public string Name => DepartureFarePlanTool.ToolName;
        public string Description => Name;
        public AdminRoleLevel MinimumRole => AdminRoleLevel.Manager;
        public bool InBriefing => false;
        public JsonElement Parameters { get; } = AdminToolSchemas.Object(new
        {
            tourCode = new { type = "string" }, date = new { type = "string" },
        });

        public Task<AdminToolResult> ExecuteAsync(AdminAccess access, JsonElement arguments, CancellationToken ct)
        {
            Arguments = arguments.Clone();
            var data = JsonSerializer.SerializeToElement(new
            {
                sellingByClass = true,
                departures = new[]
                {
                    new
                    {
                        tourCode = "SH-MB-008", departureDate = "2027-02-11", seatsLeft = 12,
                        classes = new[]
                        {
                            new FareAllocationRowDto("standard", "Tiêu chuẩn", 2_000_000m, null, 5, 0, 0, "on_sale"),
                            new FareAllocationRowDto("super_saver", "Siêu tiết kiệm", 1_400_000m, null, 2, 12, 0,
                                "at_limit"),
                        },
                    },
                },
            }, AdminToolSchemas.JsonOptions);
            return Task.FromResult(new AdminToolResult(data,
                [new AdminCardDto(AdminCardKinds.Departure, "Lịch", "/admin/departures/1283/du-bao")], "1 lịch"));
        }
    }

    private static readonly AdminAccess Manager = new(11, false, new ScopeSet(false, new HashSet<ulong> { 1 }),
        new ScopeSet(false, new HashSet<ulong> { 1 }));

    private sealed class ManyCardsTool : IAdminTool
    {
        public string Name => DepartureFarePlanTool.ToolName;
        public string Description => Name;
        public AdminRoleLevel MinimumRole => AdminRoleLevel.Manager;
        public bool InBriefing => false;
        public JsonElement Parameters => AdminToolSchemas.NoParameters;

        public Task<AdminToolResult> ExecuteAsync(AdminAccess access, JsonElement arguments, CancellationToken ct) =>
            Task.FromResult(new AdminToolResult(JsonSerializer.SerializeToElement(new { count = 8 }),
                Enumerable.Range(1, 8).Select(i => new AdminCardDto(AdminCardKinds.Departure, $"Lịch {i}",
                    $"/admin/departures/{i}/du-bao")).ToList(), "8 lịch"));
    }
}
