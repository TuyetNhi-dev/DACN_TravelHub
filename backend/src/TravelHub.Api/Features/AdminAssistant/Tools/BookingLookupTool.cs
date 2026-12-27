using System.Text.Json;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Bookings;

namespace TravelHub.Api.Features.AdminAssistant.Tools;

public sealed record BookingChangeFact(DateTime At, string Type, string Summary);

/// <summary>What the model may read about one order: no email, phone, payment reference or ticket; passenger notes
/// already wrapped as customer-written data.</summary>
public sealed record BookingFacts(string Id, string Code, string ServiceType, string ItemStatus, string Title,
    string? Subtitle, DateOnly? StartDate, decimal Total, DateTime CreatedAt, DateTime? HoldExpiresAt,
    DateTime? PaymentDueAt, string? DepartureStatus, DateTime? PaidAt, string? CustomerName,
    IReadOnlyDictionary<string, int> Passengers, IReadOnlyList<string> PassengerNotes,
    IReadOnlyList<BookingChangeFact> RecentChanges, string PaymentPlan = Bookings.PaymentPlan.Full,
    decimal? AmountPaid = null, decimal BalanceDue = 0, DateTime? BalanceDueAt = null);

/// <summary>
/// One order by its code, within what the operator may see (an order outside the scope reads as not found, as on the
/// order page).
/// </summary>
public sealed class BookingLookupTool(BookingRepository bookings) : IAdminTool
{
    public const string ToolName = "booking_lookup";
    public const int MaxCodeLength = 40;
    private const int RecentChanges = 5;

    public string Name => ToolName;
    public string Description => "Tra một đơn theo mã đơn (ví dụ DEMO-S028): trạng thái, đã trả / còn nợ và hạn trả "
        + "(đơn đặt cọc), hạn thanh toán, số khách, ghi chú hành khách và các thay đổi gần đây. Chỉ trong phạm vi "
        + "của bạn.";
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
        var id = await bookings.FindIdByCodeAsync(code, ct)
            ?? throw ApiException.NotFound($"Không tìm thấy đơn {code} trong phạm vi của bạn.");
        var facts = await FactsAsync(access, id, ct);
        return new AdminToolResult(JsonSerializer.SerializeToElement(facts, AdminToolSchemas.JsonOptions),
            [BriefingRules.BookingCard(facts.Id, facts.Code)], $"Đơn {facts.Code}: {facts.ItemStatus}.");
    }

    /// <exception cref="ApiException">404 when the order does not exist or lies outside the operator's view.</exception>
    public async Task<BookingFacts> FactsAsync(AdminAccess access, ulong bookingId, CancellationToken ct)
    {
        var row = await bookings.FindDetailAsync(bookingId, ct);
        if (row is null || !access.View.Covers(row.SellingBranchId))
            throw ApiException.NotFound("Không tìm thấy đơn trong phạm vi của bạn.");
        var s = row.Summary;
        return new BookingFacts(s.Id, s.Code, s.ServiceType, s.ItemStatus, s.Title, s.Subtitle, s.StartDate, s.Total,
            s.CreatedAt, s.HoldExpiresAt, s.PaymentDueAt, s.DepartureStatus, row.PaidAt, s.Customer?.FullName,
            row.Passengers.GroupBy(p => p.PassengerType).ToDictionary(g => g.Key, g => g.Count()),
            row.Passengers.Where(p => !string.IsNullOrWhiteSpace(p.Note))
                .Select(p => AdminAssistantRules.Untrusted(p.Note)).ToList(),
            (row.Changes ?? []).TakeLast(RecentChanges).Select(c => new BookingChangeFact(c.At, c.Type, c.Summary))
                .ToList(), s.Payment?.Plan ?? PaymentPlan.Full, s.Payment?.AmountPaid, s.Payment?.BalanceDue ?? 0,
            s.Payment?.BalanceDueAt);
    }
}
