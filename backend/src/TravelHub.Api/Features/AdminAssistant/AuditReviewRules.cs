using System.Globalization;
using System.Text.Json;
using TravelHub.Api.Common.Time;
using TravelHub.Api.Features.Admin.Audit;

namespace TravelHub.Api.Features.AdminAssistant;

/// <param name="PaidDeparture">For departure.update: the departure already had paid orders at that moment.</param>
public sealed record AuditLine(ulong Id, ulong ActorId, string ActorName, string Action, string EntityType,
    string EntityId, string Summary, string? Changes, DateTime CreatedAt, bool PaidDeparture);

/// <param name="PolicyAmount">The fee-table refund (migration 028); null when staff chose the amount freely.</param>
public sealed record RefundReviewRow(ulong Id, string BookingId, string BookingCode, decimal Amount,
    decimal? PolicyAmount, ulong CreatedBy, string CreatorName, DateTime CreatedAt);

public sealed record DateChangeReviewRow(ulong Id, string BookingId, string BookingCode, ulong CreatedBy,
    string CreatorName, DateTime CreatedAt);

public sealed record AuditReviewInput(IReadOnlyList<AuditLine> Lines, IReadOnlyList<RefundReviewRow> Refunds,
    IReadOnlyList<DateChangeReviewRow> DateChanges);

/// <param name="At">Vietnam time, "HH:mm dd/MM/yyyy".</param>
public sealed record AuditEvidence(string At, string Actor, string Text);

/// <summary>Something an admin should look at. Severity uses the briefing priorities (high, medium, low).</summary>
public sealed record AuditFinding(string Severity, string Kind, string Title, string Explanation,
    IReadOnlyList<AuditEvidence> Evidence, AdminCardDto Card);

public static class AuditFindingKinds
{
    public const string RefundAbovePolicy = "refund_above_policy";
    public const string PaidDepartureEdit = "paid_departure_edit";
    public const string MassCancel = "mass_cancel";
    public const string AfterHours = "after_hours";
    public const string AccountChange = "account_change";
    public const string FreeDateChanges = "free_date_changes";
}

/// <summary>
/// The anomaly rules of "Rà soát". Each finding says what was seen and asks for a review ("cần xem xét"); none says
/// anyone did wrong, since every case has ordinary explanations (a goodwill refund, a late shift, a cancelled trip).
/// </summary>
public static class AuditReviewRules
{
    public const int DefaultDays = 30;
    public const int BriefingDays = 7;
    public const int MaxDays = 90;
    public const int MaxEvidence = 5;
    public const decimal RefundExcessRatio = 1.2m;
    public const decimal RefundExcessMinimum = 200_000m;
    public const decimal RefundHighExcess = 5_000_000m;
    public const int MassCancelCount = 5;
    public static readonly TimeSpan MassCancelWindow = TimeSpan.FromMinutes(60);
    public const int WorkStartHour = 7;
    public const int WorkEndHour = 21;
    public const int FreeDateChangeCount = 3;
    public const int RepeatedCount = 5;

    public static readonly IReadOnlyList<string> AccusingWords =
        ["gian lận", "lừa đảo", "cố ý", "vi phạm", "ăn cắp", "biển thủ", "tham ô", "trục lợi"];

    private static readonly string[] SensitiveDepartureFields =
        ["adultPrice", "childPrice", "infantPrice", "meetingPoint", "meetingTime"];
    private static readonly string[] PriceFields = ["adultPrice", "childPrice", "infantPrice"];
    private static readonly HashSet<string> AccountActions =
        [AuditActions.UserLock, AuditActions.UserUnlock, AuditActions.StaffAssign, AuditActions.StaffRevoke];

    private static readonly AdminCardDto AuditCard = new(AdminCardKinds.Audit, "Nhật ký thao tác", "/admin/audit-logs");
    private static readonly AdminCardDto RefundsCard = new(AdminCardKinds.Refund, "Hàng đợi hoàn tiền", "/admin/refunds");

    public static IReadOnlyList<AuditFinding> Find(AuditReviewInput input) =>
        RefundFindings(input.Refunds)
            .Concat(DepartureEditFindings(input.Lines))
            .Concat(MassCancelFindings(input.Lines))
            .Concat(AfterHoursFindings(input.Lines))
            .Concat(AccountFindings(input.Lines))
            .Concat(FreeDateChangeFindings(input.DateChanges))
            .OrderBy(finding => BriefingPriority.Rank(finding.Severity)).ToList();

    public static bool AboveFeeTable(RefundReviewRow refund) => refund.PolicyAmount is not { } policy
        || (refund.Amount > policy * RefundExcessRatio && refund.Amount - policy >= RefundExcessMinimum);

    private static IEnumerable<AuditFinding> RefundFindings(IReadOnlyList<RefundReviewRow> refunds) =>
        refunds.Where(AboveFeeTable).GroupBy(r => (r.CreatedBy, r.CreatorName)).Select(group =>
        {
            var excess = group.Sum(r => r.Amount - (r.PolicyAmount ?? 0));
            var count = group.Count();
            return new AuditFinding(
                excess >= RefundHighExcess || count >= FreeDateChangeCount ? BriefingPriority.High
                    : BriefingPriority.Medium,
                AuditFindingKinds.RefundAbovePolicy, $"Hoàn tiền vượt bảng phí: {group.Key.CreatorName}",
                $"{count} khoản hoàn vượt xa bảng phí hủy (hoặc không theo bảng phí), tổng phần vượt "
                + $"{BriefingRules.Money(excess)}; cần xem xét lý do miễn/giảm phí.",
                group.Take(MaxEvidence).Select(r => Evidence(r.CreatedAt, r.CreatorName,
                    $"Đơn {r.BookingCode}: hoàn {BriefingRules.Money(r.Amount)}, bảng phí "
                    + (r.PolicyAmount is { } p ? BriefingRules.Money(p) : "không có"))).ToList(), RefundsCard);
        });

    private static IEnumerable<AuditFinding> DepartureEditFindings(IReadOnlyList<AuditLine> lines) =>
        lines.Where(l => l.Action == AuditActions.DepartureUpdate && l.PaidDeparture
                && ChangedFields(l.Changes).Overlaps(SensitiveDepartureFields))
            .GroupBy(l => l.ActorName).Select(group => new AuditFinding(
                group.Any(l => ChangedFields(l.Changes).Overlaps(PriceFields)) ? BriefingPriority.Medium
                    : BriefingPriority.Low,
                AuditFindingKinds.PaidDepartureEdit, $"Sửa giá/điểm tập trung lịch đã có khách: {group.Key}",
                $"{group.Count()} lần sửa giá hoặc điểm, giờ tập trung trên lịch đã có khách thanh toán; cần xem xét "
                + "khách đã được báo và giá trên đơn cũ không đổi.", Lines(group), AuditCard));

    private static IEnumerable<AuditFinding> MassCancelFindings(IReadOnlyList<AuditLine> lines) =>
        lines.Where(l => l.Action == AuditActions.BookingCancel).GroupBy(l => l.ActorName).Select(group =>
        {
            var burst = DensestWindow(group.OrderBy(l => l.CreatedAt).ToList());
            if (burst.Count < MassCancelCount) return null;
            return new AuditFinding(burst.Count >= MassCancelCount * 2 ? BriefingPriority.High : BriefingPriority.Medium,
                AuditFindingKinds.MassCancel, $"Hủy nhiều đơn trong thời gian ngắn: {group.Key}",
                $"{burst.Count} lần hủy hoặc hủy bớt khách trong {MassCancelWindow.TotalMinutes:0} phút; cần xem xét "
                + "lý do (ví dụ hủy lịch, đổi kế hoạch của đoàn).", Lines(burst), AuditCard);
        }).OfType<AuditFinding>();

    private static IEnumerable<AuditFinding> AfterHoursFindings(IReadOnlyList<AuditLine> lines) =>
        lines.Where(l => VietnamClock.ToVietnamTime(l.CreatedAt).Hour is < WorkStartHour or >= WorkEndHour)
            .GroupBy(l => l.ActorName).Select(group => new AuditFinding(
                group.Count() >= RepeatedCount ? BriefingPriority.Medium : BriefingPriority.Low,
                AuditFindingKinds.AfterHours, $"Thao tác ngoài giờ làm việc: {group.Key}",
                $"{group.Count()} thao tác trước {WorkStartHour}:00 hoặc sau {WorkEndHour}:00 (giờ Việt Nam); cần xem "
                + "xét có đúng ca trực không.", Lines(group), AuditCard));

    private static IEnumerable<AuditFinding> AccountFindings(IReadOnlyList<AuditLine> lines) =>
        lines.Where(l => AccountActions.Contains(l.Action)).GroupBy(l => l.ActorName).Select(group => new AuditFinding(
            group.Count() >= FreeDateChangeCount ? BriefingPriority.Medium : BriefingPriority.Low,
            AuditFindingKinds.AccountChange, $"Khóa/mở khóa tài khoản, gán/thu hồi vai trò: {group.Key}",
            $"{group.Count()} thay đổi tài khoản hoặc quyền; cần xem xét đúng yêu cầu đã duyệt.", Lines(group),
            AuditCard));

    private static IEnumerable<AuditFinding> FreeDateChangeFindings(IReadOnlyList<DateChangeReviewRow> changes) =>
        changes.GroupBy(c => c.CreatorName).Where(group => group.Count() >= FreeDateChangeCount).Select(group =>
            new AuditFinding(group.Count() >= RepeatedCount ? BriefingPriority.High : BriefingPriority.Medium,
                AuditFindingKinds.FreeDateChanges, $"Đổi ngày miễn phí nhiều lần: {group.Key}",
                $"{group.Count()} lần đổi ngày khởi hành không thu phí; cần xem xét điều kiện miễn phí đã đúng chưa.",
                group.Take(MaxEvidence).Select(c => Evidence(c.CreatedAt, c.CreatorName, $"Đơn {c.BookingCode}"))
                    .ToList(), BriefingRules.BookingCard(group.First().BookingId, group.First().BookingCode)));

    /// <summary>The largest run of lines that fits inside <see cref="MassCancelWindow"/> (lines sorted by time).</summary>
    private static IReadOnlyList<AuditLine> DensestWindow(IReadOnlyList<AuditLine> sorted)
    {
        var best = (Start: 0, Count: 0);
        for (int start = 0, end = 0; end < sorted.Count; end++)
        {
            while (sorted[end].CreatedAt - sorted[start].CreatedAt > MassCancelWindow) start++;
            if (end - start + 1 > best.Count) best = (start, end - start + 1);
        }
        return sorted.Skip(best.Start).Take(best.Count).ToList();
    }

    private static HashSet<string> ChangedFields(string? changes)
    {
        if (string.IsNullOrWhiteSpace(changes)) return [];
        using var document = JsonDocument.Parse(changes);
        return document.RootElement.ValueKind == JsonValueKind.Object
            ? document.RootElement.EnumerateObject().Select(p => p.Name).ToHashSet() : [];
    }

    private static IReadOnlyList<AuditEvidence> Lines(IEnumerable<AuditLine> lines) =>
        lines.Take(MaxEvidence).Select(l => Evidence(l.CreatedAt, l.ActorName, l.Summary)).ToList();

    private static AuditEvidence Evidence(DateTime utc, string actor, string text) => new(
        VietnamClock.ToVietnamTime(utc).ToString("HH:mm dd/MM/yyyy", CultureInfo.InvariantCulture), actor, text);

    public static bool Accuses(string text) =>
        AccusingWords.Any(word => text.Contains(word, StringComparison.OrdinalIgnoreCase));

    public static string Summary(IReadOnlyList<AuditFinding> findings) => findings.Count == 0
        ? "Không thấy điểm nào cần xem xét trong khoảng thời gian này."
        : $"Có {findings.Count} điểm cần xem xét ({findings.Count(f => f.Severity == BriefingPriority.High)} mức cao). "
          + "Đây là gợi ý rà soát theo quy tắc, không phải kết luận.";
}
