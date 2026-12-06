using TravelHub.Api.Features.Tours;

namespace TravelHub.Api.Features.Assistant;

/// <summary>
/// The 2–3 "hỏi tiếp" buttons under a reply, built by rules from what the tools found (no extra model call, so
/// they cost nothing and never invent a tour). A tour named here is one the reply just showed as a card.
/// </summary>
public static class AssistantFollowUps
{
    public const int MaxFollowUps = 3;
    public const int MaxTitleLength = 40;

    private static readonly string[] AfterPolicy =
        ["Thanh toán bằng những cách nào?", "Hủy tour có mất phí không?", "Gợi ý tour cuối tuần từ Sài Gòn"];

    private static readonly string[] AfterHolidays =
        ["Tour 3 ngày cho kỳ nghỉ gần nhất", "Tour Tết từ Sài Gòn", "Chính sách hủy tour"];

    private static readonly string[] Default =
        ["Gợi ý tour cuối tuần từ Sài Gòn", "Các kỳ nghỉ lễ sắp tới", "Chính sách hủy tour"];

    public static IReadOnlyList<string> For(AssistantFindings findings, string question)
    {
        var options = findings.Tours.Count > 0 ? AboutTour(findings.Tours[0])
            : findings.Tools.Contains(AssistantToolbox.HolidayBreaks) ? AfterHolidays
            : findings.Tools.Contains(AssistantToolbox.GetPolicy) ? AfterPolicy
            : Default;
        // The question just asked is never offered again.
        var asked = Comparable(question);
        return options.Where(option => Comparable(option) != asked).Take(MaxFollowUps).ToList();
    }

    private static string Comparable(string text) => SearchText.Normalize(text).TrimEnd('?', '.', '!', ' ');

    private static string[] AboutTour(TourSummaryDto tour)
    {
        var title = tour.Title.Length <= MaxTitleLength ? tour.Title : tour.Title[..(MaxTitleLength - 1)] + "…";
        return
        [
            $"Lịch khởi hành của “{title}”",
            $"“{title}” gồm những dịch vụ gì?",
            $"Tour tương tự “{title}”",
        ];
    }
}
