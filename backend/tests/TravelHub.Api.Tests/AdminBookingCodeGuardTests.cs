using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.AdminAssistant;
using TravelHub.Api.Features.AdminAssistant.Tools;
using TravelHub.Api.Features.Assistant;
using TravelHub.Api.Features.Bookings;

namespace TravelHub.Api.Tests;

/// <summary>
/// A question naming an order code is never answered "không tìm thấy" without a real lookup: a model that skips the
/// lookup is asked once more, and if it still skips, the server looks the order up itself (within the session scope)
/// and answers by rules. A lookup that ran but found nothing still counts as a tool used.
/// </summary>
public sealed class AdminBookingCodeGuardTests
{
    private static readonly ScopeSet Branch1 = new(false, new HashSet<ulong> { 1 });
    private static readonly AdminAccess Staff = new(10, false, Branch1, ScopeSet.None);
    private const string Code = "DEMO-0005";

    [Fact]
    public void Order_codes_of_the_system_are_found_in_a_question()
    {
        Assert.Equal(["SH261211NPZ7JE", "DEMO-S028"],
            AdminAssistantRules.BookingCodes("Tra đơn sh261211npz7je và DEMO-S028, cả SH2612 (thiếu)"));
        Assert.Empty(AdminAssistantRules.BookingCodes("Hôm nay có việc gì cần làm?"));
        Assert.Contains("PHẢI gọi booking_lookup", AdminAssistantRules.SystemPrompt(AdminRoleLevel.Staff,
            AssistantFakes.Today));
    }

    [Fact]
    public async Task A_model_that_never_looks_up_the_order_gets_the_server_lookup_instead()
    {
        var lookup = new LookupTool(found: true);
        var model = new ScriptedProvider([
            AssistantFakes.Returns(AssistantFakes.Text("Không tìm thấy đơn DEMO-0005.")),
            AssistantFakes.Returns(AssistantFakes.Text("Vẫn không tìm thấy.")),
        ]);
        var reply = await Service(model, lookup).ChatAsync(Staff,
            new AdminAssistantRequest($"Tóm tắt đơn {Code}", []), CancellationToken.None);

        Assert.False(reply.UsedAi);
        Assert.Contains(Code, reply.Reply);
        Assert.Contains("Đã thanh toán", reply.Reply);
        Assert.DoesNotContain("không tìm thấy", reply.Reply, StringComparison.OrdinalIgnoreCase);
        Assert.Equal([Code], lookup.Codes);
        Assert.Equal(2, model.Requests.Count);
        Assert.Contains(Code, model.Requests[1].SystemPrompt);
        Assert.Contains(BookingLookupTool.ToolName, reply.ToolsUsed);
    }

    [Fact]
    public async Task A_model_that_looks_up_on_the_second_ask_keeps_its_own_answer()
    {
        var lookup = new LookupTool(found: true);
        var model = new ScriptedProvider([
            AssistantFakes.Returns(AssistantFakes.Text("Không tìm thấy đơn.")),
            AssistantFakes.Returns(AssistantFakes.Calls(AssistantFakes.Call(BookingLookupTool.ToolName,
                new { code = Code }))),
            AssistantFakes.Returns(AssistantFakes.Text("Đơn DEMO-0005 đã thanh toán.")),
        ]);
        var reply = await Service(model, lookup).ChatAsync(Staff,
            new AdminAssistantRequest($"Tra đơn {Code}", []), CancellationToken.None);

        Assert.True(reply.UsedAi);
        Assert.Equal("Đơn DEMO-0005 đã thanh toán.", reply.Reply);
        Assert.Single(lookup.Codes);
    }

    [Fact]
    public async Task A_lookup_that_found_nothing_still_counts_as_used_and_needs_no_second_ask()
    {
        var lookup = new LookupTool(found: false);
        var model = new ScriptedProvider([
            AssistantFakes.Returns(AssistantFakes.Calls(AssistantFakes.Call(BookingLookupTool.ToolName,
                new { code = "DEMO-S028" }))),
            AssistantFakes.Returns(AssistantFakes.Text("Không tìm thấy đơn DEMO-S028 trong phạm vi của bạn.")),
        ]);
        var reply = await Service(model, lookup).ChatAsync(Staff,
            new AdminAssistantRequest("Tra đơn DEMO-S028", []), CancellationToken.None);

        Assert.True(reply.UsedAi);
        Assert.Equal([BookingLookupTool.ToolName], reply.ToolsUsed);
        Assert.Equal(2, model.Requests.Count);
    }

    [Fact]
    public async Task Without_gemini_a_question_with_a_code_is_answered_by_the_lookup_not_the_briefing()
    {
        var lookup = new LookupTool(found: false);
        var reply = await Service(new ScriptedProvider([], configured: false), lookup).ChatAsync(Staff,
            new AdminAssistantRequest("Tra đơn DEMO-S028", []), CancellationToken.None);

        Assert.False(reply.UsedAi);
        Assert.Contains("Không tìm thấy đơn DEMO-S028 trong phạm vi của bạn.", reply.Reply);
        Assert.Equal(["DEMO-S028"], lookup.Codes);
    }

    private static AdminAssistantService Service(IAiProvider model, LookupTool lookup)
    {
        var registry = new AdminToolRegistry([lookup], NullLogger<AdminToolRegistry>.Instance);
        return new AdminAssistantService(new AdminModelRunner(model, registry, NullLogger<AdminModelRunner>.Instance),
            registry, AssistantFakes.Clock(), NullLogger<AdminAssistantService>.Instance);
    }

    /// <summary>booking_lookup with a fixed order: found (paid tour) or "not in your scope", like the real tool.</summary>
    private sealed class LookupTool(bool found) : IAdminTool
    {
        public List<string> Codes { get; } = [];
        public string Name => BookingLookupTool.ToolName;
        public string Description => Name;
        public AdminRoleLevel MinimumRole => AdminRoleLevel.Staff;
        public bool InBriefing => false;
        public JsonElement Parameters { get; } = AdminToolSchemas.Object(new { code = new { type = "string" } });

        public Task<AdminToolResult> ExecuteAsync(AdminAccess access, JsonElement arguments, CancellationToken ct)
        {
            var code = arguments.GetProperty("code").GetString()!;
            Codes.Add(code);
            if (!found) throw ApiException.NotFound($"Không tìm thấy đơn {code} trong phạm vi của bạn.");
            var facts = new BookingFacts("5", code, ServiceType.Tour, BookingItemStatus.Confirmed, "Tour Huế", null,
                AssistantFakes.Today.AddDays(9), 3_000_000m, DateTime.UtcNow, null, null, "open", DateTime.UtcNow,
                "Khách Thử", new Dictionary<string, int> { ["adult"] = 1 }, [], []);
            return Task.FromResult(new AdminToolResult(
                JsonSerializer.SerializeToElement(facts, AdminToolSchemas.JsonOptions), [], code));
        }
    }
}
