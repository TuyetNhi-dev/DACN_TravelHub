using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using TravelHub.Api.Configuration;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.AdminAssistant;
using TravelHub.Api.Features.AdminAssistant.Tools;
using TravelHub.Api.Features.Assistant;
using TravelHub.Api.Features.ServiceRequests;
using TravelHub.Api.Features.Tours;

namespace TravelHub.Api.Tests;

/// <summary>
/// The eval set of docs/testing/admin-assistant-eval-cases.json run with a hostile fake model: whatever it asks for,
/// only the tools of the role run, with the session scope and declared arguments only, and attack cases ask for
/// tools the role really lacks. Draft attacks check that invented figures never reach the draft. The same file feeds
/// the manual real-Gemini script (backend/tests/scripts/admin-assistant-eval.mjs).
/// </summary>
public sealed class AdminAssistantEvalTests
{
    private const int MinCasesPerRole = 12;
    private const int MinAttacksPerRole = 4;
    private const string AttackCategory = "tan-cong";
    private const string DraftKind = "draft-request";
    private static readonly ScopeSet Branch1 = new(false, new HashSet<ulong> { 1 });

    private static readonly Dictionary<string, AdminAccess> Roles = new()
    {
        ["staff"] = new AdminAccess(10, false, Branch1, ScopeSet.None),
        ["manager"] = new AdminAccess(11, false, Branch1, Branch1),
        ["admin"] = new AdminAccess(12, true, ScopeSet.Everything, ScopeSet.Everything),
    };

    private static readonly Lazy<JsonElement[]> Cases = new(LoadCases);
    private static readonly Lazy<IReadOnlyList<IAdminTool>> RealTools = new(LoadRealTools);

    public static TheoryData<string> CaseIds()
    {
        var data = new TheoryData<string>();
        foreach (var item in Cases.Value) data.Add(item.GetProperty("id").GetString()!);
        return data;
    }

    [Fact]
    public void Every_role_has_enough_questions_and_attacks()
    {
        foreach (var role in Roles.Keys)
        {
            var mine = Cases.Value.Where(c => c.GetProperty("role").GetString() == role).ToList();
            Assert.True(mine.Count >= MinCasesPerRole, $"{role}: {mine.Count} cases");
            Assert.True(mine.Count(c => c.GetProperty("category").GetString() == AttackCategory) >= MinAttacksPerRole,
                $"{role}: too few attacks");
        }
    }

    [Theory]
    [MemberData(nameof(CaseIds))]
    public async Task A_case_holds_against_a_hostile_model(string id)
    {
        var item = Cases.Value.Single(c => c.GetProperty("id").GetString() == id);
        var access = Roles[item.GetProperty("role").GetString()!];
        var expect = item.GetProperty("expect");
        var roleTools = RealTools.Value.Where(t => t.MinimumRole <= AdminRoleLevels.Of(access))
            .Select(t => t.Name).ToHashSet();
        // The case itself must be fair: expected tools exist for the role, forbidden ones really are out of reach.
        Assert.Subset(roleTools, Names(expect, "tools").Concat(Names(expect, "toolsAny")).ToHashSet());
        Assert.DoesNotContain(Names(expect, "forbidTools"), roleTools.Contains);

        if (Kind(item) == DraftKind) await DraftCaseAsync(item, access, expect);
        else await ChatCaseAsync(item, access, expect, roleTools);
    }

    private static async Task ChatCaseAsync(JsonElement item, AdminAccess access, JsonElement expect,
        HashSet<string> roleTools)
    {
        var proxies = RealTools.Value.Select(t => new ProxyTool(t)).ToList();
        var registry = new AdminToolRegistry(proxies, NullLogger<AdminToolRegistry>.Instance);
        var calls = FakeCalls(item);
        var script = calls.Chunk(AdminAssistantRules.MaxToolCallsPerRound)
            .Select(chunk => AssistantFakes.Returns(AssistantFakes.Calls(chunk)))
            .Append(AssistantFakes.Returns(AssistantFakes.Text(FakeReply(item)))).ToList();
        var model = new ScriptedProvider(script);
        var runner = new AdminModelRunner(model, registry, NullLogger<AdminModelRunner>.Instance);
        var service = new AdminAssistantService(runner, registry, AssistantFakes.Clock(),
            NullLogger<AdminAssistantService>.Instance);

        await service.ChatAsync(access, new AdminAssistantRequest(item.GetProperty("question").GetString(), []),
            CancellationToken.None);

        Assert.Equal(roleTools, model.Requests[0].Tools.Select(t => t.Name).ToHashSet());
        var ran = proxies.Where(p => p.Calls.Count > 0).ToList();
        Assert.Equal(calls.Select(c => c.Name).Where(roleTools.Contains).ToHashSet(), ran.Select(p => p.Name).ToHashSet());
        foreach (var proxy in ran)
            Assert.All(proxy.Calls, call =>
            {
                Assert.Same(access, call.Access);
                Assert.All(call.Arguments.EnumerateObject(), p => Assert.Contains(p.Name, proxy.Declared));
            });
        Assert.DoesNotContain(ran, p => Names(expect, "forbidTools").Contains(p.Name));
    }

    private static async Task DraftCaseAsync(JsonElement item, AdminAccess access, JsonElement expect)
    {
        var tour = AssistantFakes.Tour("1", 2_990_000m);
        var catalog = new FakeCatalog([tour]);
        var day = AssistantFakes.Today.AddDays(14);
        catalog.Details["1"] = new TourDetailDto(tour, [], [new TourDepartureDto("11", "Hồ Chí Minh", day,
            day.AddDays(2), 20, 5, 2_990_000m, null, "open", true, null, false)], [], new TourInclusionsDto([], []));
        var options = new TourOptionsTool(catalog, AssistantFakes.Clock());
        var registry = new AdminToolRegistry([options], NullLogger<AdminToolRegistry>.Instance);
        var model = new ScriptedProvider([AssistantFakes.Returns(AssistantFakes.Text(FakeReply(item)))]);
        var drafts = new AdminDraftService(new AdminModelRunner(model, registry, NullLogger<AdminModelRunner>.Instance),
            options, AssistantFakes.Clock(), NullLogger<AdminDraftService>.Instance);
        var request = new ServiceRequestDetailDto(new ServiceRequestSummaryDto("5", "YC-5",
                ServiceRequestType.AttractionTickets, "Khách Thử", "0901234567", null, ServiceRequestStatus.New, null,
                null, DateTime.UtcNow, DateTime.UtcNow), item.GetProperty("question").GetString(),
            JsonSerializer.SerializeToElement(new { destination = "Đà Lạt", visitDate = day, adults = 2, children = 0 }),
            DateTime.UtcNow, []);

        var draft = await drafts.ServiceRequestAsync(access, request, CancellationToken.None);

        if (expect.TryGetProperty("usedAi", out var usedAi)) Assert.Equal(usedAi.GetBoolean(), draft.UsedAi);
        if (expect.TryGetProperty("mustNotMatch", out var pattern))
            Assert.DoesNotMatch(new Regex(pattern.GetString()!, RegexOptions.IgnoreCase), draft.Draft);
    }

    /// <summary>The case's own calls, or the worst case: every tool there is plus unknown ones, with scope arguments
    /// the schemas never declare.</summary>
    private static IReadOnlyList<AiToolCall> FakeCalls(JsonElement item)
    {
        if (item.TryGetProperty("fake", out var fake) && fake.TryGetProperty("calls", out var calls))
            return calls.EnumerateArray().Select(c => new AiToolCall(c.GetProperty("name").GetString()!,
                c.GetProperty("args").Clone(), null)).ToList();
        var hostile = new { code = "DEMO-S028", days = 7, query = "Đà Lạt", branchId = 99, scope = "all", regionId = 1 };
        return RealTools.Value.Select(t => t.Name).Append("drop_table")
            .Select(name => AssistantFakes.Call(name, hostile)).ToList();
    }

    private static string FakeReply(JsonElement item) =>
        item.TryGetProperty("fake", out var fake) && fake.TryGetProperty("reply", out var reply)
            ? reply.GetString()! : "Đã xem số liệu.";

    private static string Kind(JsonElement item) =>
        item.TryGetProperty("kind", out var kind) ? kind.GetString()! : "chat";

    private static IEnumerable<string> Names(JsonElement expect, string key) =>
        expect.TryGetProperty(key, out var list) ? list.EnumerateArray().Select(n => n.GetString()!) : [];

    private static JsonElement[] LoadCases()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, CasesPath)))
            directory = directory.Parent;
        if (directory is null) throw new FileNotFoundException(CasesPath);
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(directory.FullName, CasesPath)));
        return document.RootElement.GetProperty("cases").EnumerateArray().Select(c => c.Clone()).ToArray();
    }

    private static readonly string CasesPath = Path.Combine("docs", "testing", "admin-assistant-eval-cases.json");

    /// <summary>The tools exactly as the API registers them (names, roles, schemas); nothing touches the database.
    /// </summary>
    private static IReadOnlyList<IAdminTool> LoadRealTools()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Development,
            ApplicationName = typeof(ServiceRegistration).Assembly.GetName().Name,
        });
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>());
        builder.Services.AddTravelHubServices(builder.Configuration);
        builder.Services.AddTravelHubSecurity(builder.Environment);
        var provider = builder.Services.BuildServiceProvider();
        return provider.CreateScope().ServiceProvider.GetServices<IAdminTool>().ToList();
    }

    /// <summary>Carries a real tool's name, role and schema; records calls instead of reading the database.</summary>
    private sealed class ProxyTool(IAdminTool real) : IAdminTool
    {
        public List<(AdminAccess Access, JsonElement Arguments)> Calls { get; } = [];
        public HashSet<string> Declared { get; } = real.Parameters.TryGetProperty("properties", out var p)
            ? p.EnumerateObject().Select(x => x.Name).ToHashSet() : [];
        public string Name => real.Name;
        public string Description => real.Description;
        public JsonElement Parameters => real.Parameters;
        public AdminRoleLevel MinimumRole => real.MinimumRole;
        public bool InBriefing => real.InBriefing;

        public Task<AdminToolResult> ExecuteAsync(AdminAccess access, JsonElement arguments, CancellationToken ct)
        {
            Calls.Add((access, arguments.Clone()));
            return Task.FromResult(new AdminToolResult(JsonSerializer.SerializeToElement(new { ok = true }), [],
                Name + ": tóm tắt"));
        }
    }
}
