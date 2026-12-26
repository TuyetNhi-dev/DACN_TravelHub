using System.Text.Json;
using TravelHub.Api.Common.Time;
using TravelHub.Api.Features.Admin.Access;

namespace TravelHub.Api.Features.AdminAssistant.Tools;

/// <summary>Hotel and flight orders waiting for the partner too long. Staff chase partners, so any operator may ask,
/// within the orders they can see.</summary>
public sealed class PartnerOrdersOverdueTool(AdminAssistantRepository repository, VietnamClock clock) : IAdminTool
{
    public string Name => "partner_orders_overdue";
    public string Description => "Đơn khách sạn/vé máy bay chờ đối tác xác nhận quá "
        + $"{BriefingRules.PartnerOverdueHours} giờ trong phạm vi của bạn.";
    public JsonElement Parameters => AdminToolSchemas.NoParameters;
    public AdminRoleLevel MinimumRole => AdminRoleLevel.Staff;
    public bool InBriefing => true;

    public async Task<AdminToolResult> ExecuteAsync(AdminAccess access, JsonElement arguments, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var rows = await repository.PartnerOverdueAsync(access.View,
            now.AddHours(-BriefingRules.PartnerOverdueHours), ct);
        return AdminToolSchemas.FromTasks("Đơn đối tác quá hạn", BriefingRules.PartnerTasks(rows, now));
    }
}
