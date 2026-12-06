using System.Text.Json;

namespace TravelHub.Api.Features.Assistant;

/// <summary>A working day that, taken as leave, joins the break to the next weekend.</summary>
public sealed record HolidayBridge(DateOnly LeaveDate, DateOnly Start, DateOnly End, int Days);

/// <summary>One run of statutory days off plus the weekend around it (same shape as /ky-nghi).</summary>
public sealed record HolidayBreak(DateOnly Start, DateOnly End, int Days, IReadOnlyList<string> HolidayNames,
    string? ScheduleNote, HolidayBridge? Bridge);

/// <summary>
/// The holiday breaks of /ky-nghi, exported from the frontend lib by "npm run export:assistant-knowledge" and embedded
/// in the assembly, so the assistant and the page never disagree. A frontend test fails when the file drifts.
/// </summary>
public sealed class AssistantHolidays(IReadOnlyList<HolidayBreak> breaks)
{
    public const string ResourceName = "assistant-holidays.json";
    public const int MaxMonths = 12;
    public const string PageUrl = "/ky-nghi";

    public static AssistantHolidays LoadEmbedded()
    {
        using var stream = typeof(AssistantHolidays).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Embedded resource {ResourceName} is missing.");
        using var document = JsonDocument.Parse(stream);
        var breaks = document.RootElement.GetProperty("breaks").Deserialize<List<HolidayBreak>>(
            new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? [];
        return new AssistantHolidays(breaks);
    }

    /// <summary>
    /// Breaks not yet over that start within the next <paramref name="months"/> months. A bridge day already past is
    /// dropped: the export picked it from 1 January, not from today.
    /// </summary>
    public IReadOnlyList<HolidayBreak> Upcoming(DateOnly today, int months) => breaks
        .Where(b => b.End >= today && b.Start < today.AddMonths(months))
        .Select(b => b.Bridge is { } bridge && bridge.LeaveDate < today ? b with { Bridge = null } : b)
        .ToList();
}
