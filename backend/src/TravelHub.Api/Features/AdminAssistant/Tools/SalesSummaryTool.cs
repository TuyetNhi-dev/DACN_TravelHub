using System.Text.Json;
using TravelHub.Api.Common.Time;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.AdminStats;

namespace TravelHub.Api.Features.AdminAssistant.Tools;

/// <summary>The figure cards of /admin/thong-ke (same service, same formula: revenue is collected minus refunded),
/// for the last N days of what the manager manages.</summary>
public sealed class SalesSummaryTool(AdminStatsService stats, VietnamClock clock) : IAdminTool
{
    public const int DefaultDays = 30;
    public const int MaxDays = 90;

    public string Name => "sales_summary";
    public string Description => "Doanh thu thuần (đã thu trừ đã hoàn), số đơn, đơn đã xác nhận, tỷ lệ hủy và giá trị "
        + "đơn trung bình của N ngày gần nhất trong phạm vi quản lý, so với kỳ liền trước. Cùng công thức trang Thống kê.";
    public JsonElement Parameters { get; } = AdminToolSchemas.Object(new
    {
        days = new { type = "integer", description = $"Số ngày gần nhất, 1–{MaxDays}, mặc định {DefaultDays}." },
    });
    public AdminRoleLevel MinimumRole => AdminRoleLevel.Manager;
    public bool InBriefing => false;

    public async Task<AdminToolResult> ExecuteAsync(AdminAccess access, JsonElement arguments, CancellationToken ct)
    {
        var days = arguments.TryGetProperty("days", out var value) && value.TryGetInt32(out var asked)
            ? Math.Clamp(asked, 1, MaxDays) : DefaultDays;
        var today = clock.Today;
        var period = new StatsPeriod(today.AddDays(1 - days), today);
        var cards = await stats.CardsAsync(access.Manage, period, ct);
        var data = JsonSerializer.SerializeToElement(new { period.From, period.To, cards },
            AdminToolSchemas.JsonOptions);
        var revenue = cards.Revenue.Value is { } v ? BriefingRules.Money(v) : "không có";
        return new AdminToolResult(data, [], $"Doanh thu thuần {days} ngày: {revenue}.");
    }
}
