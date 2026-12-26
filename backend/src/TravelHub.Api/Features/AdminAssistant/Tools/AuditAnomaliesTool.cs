using System.Text.Json;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Assistant;

namespace TravelHub.Api.Features.AdminAssistant.Tools;

/// <summary>Points of the audit log worth a review, found by <see cref="AuditReviewRules"/>. Admins only: it reads
/// every branch and names staff.</summary>
public sealed class AuditAnomaliesTool(AuditReviewFinder finder) : IAdminTool
{
    public string Name => "audit_anomalies";
    public string Description => "Điểm bất thường trong nhật ký thao tác N ngày gần nhất (theo quy tắc): hoàn tiền vượt "
        + "bảng phí, sửa giá/điểm tập trung lịch đã có khách, hủy hàng loạt, thao tác ngoài giờ, khóa tài khoản/đổi "
        + "quyền, đổi ngày miễn phí nhiều lần. Chỉ là gợi ý cần xem xét, không phải kết luận.";
    public JsonElement Parameters { get; } = AdminToolSchemas.Object(new
    {
        days = new { type = "integer", description = $"Số ngày gần nhất, 1–{AuditReviewRules.MaxDays}." },
    });
    public AdminRoleLevel MinimumRole => AdminRoleLevel.Admin;
    public bool InBriefing => true;

    public async Task<AdminToolResult> ExecuteAsync(AdminAccess access, JsonElement arguments, CancellationToken ct)
    {
        var days = ToolArguments.Int(arguments, "days", 1, AuditReviewRules.MaxDays) ?? AuditReviewRules.BriefingDays;
        var findings = await finder.FindAsync(days, ct);
        var tasks = findings.Select(f => new AdminBriefingTask(f.Severity, f.Title, f.Explanation, f.Card)).ToList();
        var result = AdminToolSchemas.FromTasks("Nhật ký cần xem xét", tasks);
        var data = JsonSerializer.SerializeToElement(new { days, findings = findings.Select(f => new
        {
            f.Severity, f.Kind, f.Title, f.Explanation, f.Evidence,
        }) }, AdminToolSchemas.JsonOptions);
        return result with { Data = data };
    }
}
