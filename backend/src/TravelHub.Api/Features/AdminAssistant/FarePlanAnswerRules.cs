using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using TravelHub.Api.Features.RevenueManagement;

namespace TravelHub.Api.Features.AdminAssistant;

/// <summary>
/// Without a model, a question naming a tour code and a departure day ("SH-MB-008 ngày 11/02/2027") is answered by
/// rules from departure_fare_plan for that departure, instead of the generic briefing. Pure: no I/O.
/// </summary>
public static partial class FarePlanAnswerRules
{
    public const string Header = "Phân bổ chỗ theo hạng giá (không dùng AI):";

    [GeneratedRegex(@"\bSH-[A-Z]{2}-\d{3}\b", RegexOptions.IgnoreCase)]
    private static partial Regex TourCodePattern();

    [GeneratedRegex(@"\b(\d{1,2})/(\d{1,2})/(\d{4})\b")]
    private static partial Regex DatePattern();

    /// <summary>The tool arguments the question names, or null when it lacks a tour code or a valid date.</summary>
    public static object? Arguments(string question)
    {
        var code = TourCodePattern().Match(question);
        var date = DatePattern().Match(question);
        if (!code.Success || !date.Success) return null;
        static string Two(Group part) => part.Value.PadLeft(2, '0');
        var text = $"{date.Groups[3].Value}-{Two(date.Groups[2])}-{Two(date.Groups[1])}";
        if (!DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            return null;
        return new { tourCode = code.Value.ToUpperInvariant(), date = text };
    }

    private sealed record PlanData(IReadOnlyList<PlanDeparture> Departures, bool SellingByClass);

    private sealed record PlanDeparture(string TourCode, DateOnly DepartureDate, int SeatsLeft,
        IReadOnlyList<FareAllocationRowDto> Classes);

    /// <summary>One line per departure and per class, from the tool data exactly (no figure added).</summary>
    public static IReadOnlyList<string> Lines(JsonElement data)
    {
        var plan = data.Deserialize<PlanData>(Tools.AdminToolSchemas.JsonOptions);
        var lines = new List<string>();
        foreach (var d in plan?.Departures ?? [])
        {
            lines.Add($"Lịch {d.TourCode} ngày {d.DepartureDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}:"
                + $" còn {d.SeatsLeft} chỗ{(plan!.SellingByClass ? "" : " (chế độ gợi ý)")}.");
            lines.AddRange(d.Classes.Select(c => $"- {c.Name}: {BriefingRules.Money(c.AdultPrice)}, giữ "
                + $"{c.ProtectionLevel} chỗ cho hạng cao hơn, đã bán {c.Sold}, {StateLabel(c.State)}."));
        }
        return lines;
    }

    private static string StateLabel(string state) => state switch
    {
        FareAllocationStates.OnSale => "đang bán",
        FareAllocationStates.AtLimit => "đã đóng (chạm giới hạn)",
        FareAllocationStates.SalesEnded => "hết hạn mua",
        _ => state,
    };
}
