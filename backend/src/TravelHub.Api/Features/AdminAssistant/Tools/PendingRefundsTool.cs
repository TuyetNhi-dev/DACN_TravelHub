using System.Text.Json;
using TravelHub.Api.Common.Time;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Admin.Bookings;
using TravelHub.Api.Features.Bookings;

namespace TravelHub.Api.Features.AdminAssistant.Tools;

/// <summary>Refunds that need a manager: pending too long, needing a second person, or failed and not retried.
/// </summary>
public sealed class PendingRefundsTool(RefundQueueRepository refunds, VietnamClock clock) : IAdminTool
{
    // shortcut: the oldest MaxRows pending and failed refunds only; page through the queue if a scope ever has more.
    private const int MaxRows = 100;

    public string Name => "pending_refunds";
    public string Description => "Khoản hoàn tiền cần xử lý trong phạm vi quản lý: chờ quá "
        + $"{BriefingRules.RefundPendingDays} ngày, cần người thứ hai xác nhận, hoặc thất bại mà chưa tạo lại.";
    public JsonElement Parameters => AdminToolSchemas.NoParameters;
    public AdminRoleLevel MinimumRole => AdminRoleLevel.Manager;
    public bool InBriefing => true;

    public async Task<AdminToolResult> ExecuteAsync(AdminAccess access, JsonElement arguments, CancellationToken ct)
    {
        var (pending, _) = await refunds.ListAsync(access.Manage, RefundStatus.Pending, 0, MaxRows, ct);
        var (failed, _) = await refunds.ListAsync(access.Manage, RefundStatus.Failed, 0, MaxRows, ct);
        var rows = pending.Concat(failed).Select(row => row.Item).ToList();
        return AdminToolSchemas.FromTasks("Hoàn tiền cần xử lý", BriefingRules.RefundTasks(rows, clock.UtcNow));
    }
}
