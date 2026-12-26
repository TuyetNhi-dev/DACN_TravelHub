using System.Text.Json;
using TravelHub.Api.Common.Time;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Admin.Departures;

namespace TravelHub.Api.Features.AdminAssistant.Tools;

/// <summary>Departures to decide on: under the paid minimum, near the sales cut-off, or past it and not closed.
/// Managers act on the departures they manage, so the scope is <see cref="AdminAccess.Manage"/>.</summary>
public sealed class DeparturesNeedingAttentionTool(AdminAssistantRepository repository,
    UnderMinimumRepository underMinimum, VietnamClock clock) : IAdminTool
{
    public string Name => "departures_needing_attention";
    public string Description => "Lịch khởi hành cần quyết định trong phạm vi quản lý: chưa đủ khách tối thiểu đã thanh "
        + "toán, sắp hết hạn nhận khách, hoặc đã qua hạn chót mà chưa Chốt danh sách.";
    public JsonElement Parameters => AdminToolSchemas.NoParameters;
    public AdminRoleLevel MinimumRole => AdminRoleLevel.Manager;
    public bool InBriefing => true;

    public async Task<AdminToolResult> ExecuteAsync(AdminAccess access, JsonElement arguments, CancellationToken ct)
    {
        var today = clock.Today;
        var cutOffs = await repository.CutOffDeparturesAsync(access.Manage, today, BriefingRules.CutOffWarningDays, ct);
        var under = await underMinimum.ListAsync(access.Manage, today, ct);
        return AdminToolSchemas.FromTasks("Lịch cần quyết định", BriefingRules.DepartureTasks(cutOffs, under, today));
    }
}
