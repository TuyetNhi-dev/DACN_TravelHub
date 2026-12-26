using System.Text.Json;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Bookings;

namespace TravelHub.Api.Features.AdminAssistant.Tools;

/// <summary>
/// One order by its code, within what the operator may see (an order outside the scope reads as not found, as on the
/// order page). The model gets no email, phone, payment reference or ticket: only what a summary needs, and
/// passenger notes wrapped as customer-written data.
/// </summary>
public sealed class BookingLookupTool(BookingRepository bookings) : IAdminTool
{
    public const int MaxCodeLength = 40;
    private const int RecentChanges = 5;

    public string Name => "booking_lookup";
    public string Description => "Tra một đơn theo mã đơn (ví dụ DEMO-S028): trạng thái, hạn thanh toán, số khách, ghi "
        + "chú hành khách và các thay đổi gần đây. Chỉ trong phạm vi của bạn.";
    public JsonElement Parameters { get; } = AdminToolSchemas.Object(new
    {
        code = new { type = "string", description = "Mã đơn khách hoặc nhân viên cung cấp." },
    }, "code");
    public AdminRoleLevel MinimumRole => AdminRoleLevel.Staff;
    public bool InBriefing => false;

    public async Task<AdminToolResult> ExecuteAsync(AdminAccess access, JsonElement arguments, CancellationToken ct)
    {
        var code = arguments.TryGetProperty("code", out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()!.Trim().ToUpperInvariant() : "";
        if (code.Length is 0 or > MaxCodeLength) throw ApiException.BadRequest("Cần mã đơn hợp lệ.");
        var id = await bookings.FindIdByCodeAsync(code, ct);
        var row = id is { } found ? await bookings.FindDetailAsync(found, ct) : null;
        if (row is null || !access.View.Covers(row.SellingBranchId))
            throw ApiException.NotFound($"Không tìm thấy đơn {code} trong phạm vi của bạn.");
        var summary = row.Summary;
        var data = JsonSerializer.SerializeToElement(new
        {
            summary.Code, summary.ServiceType, summary.ItemStatus, summary.Title, summary.Subtitle, summary.StartDate,
            summary.Total, summary.CreatedAt, summary.HoldExpiresAt, summary.PaymentDueAt, summary.DepartureStatus,
            row.PaidAt, customerName = summary.Customer?.FullName,
            passengers = row.Passengers.GroupBy(p => p.PassengerType).ToDictionary(g => g.Key, g => g.Count()),
            passengerNotes = row.Passengers.Where(p => !string.IsNullOrWhiteSpace(p.Note))
                .Select(p => AdminAssistantRules.Untrusted(p.Note)).ToList(),
            recentChanges = (row.Changes ?? []).TakeLast(RecentChanges).Select(c => new { c.At, c.Type, c.Summary }),
        }, AdminToolSchemas.JsonOptions);
        return new AdminToolResult(data, [BriefingRules.BookingCard(summary.Id, summary.Code)],
            $"Đơn {summary.Code}: {summary.ItemStatus}.");
    }
}
