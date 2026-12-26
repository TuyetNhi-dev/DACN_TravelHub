using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using TravelHub.Api.Common.Time;

namespace TravelHub.Api.Features.AdminAssistant;

/// <summary>
/// A draft may only quote money and dates that the tools returned (or the request itself gave). Anything else is
/// treated as invented, and the caller falls back to the rule draft instead of showing it.
/// </summary>
public static partial class DraftVerification
{
    /// <summary>Amounts written with thousand separators (2.990.000) or as five digits or more (2990000); years and
    /// guest counts stay out.</summary>
    [GeneratedRegex(@"\b\d{1,3}(?:[.,]\d{3})+\b|\b\d{5,}\b")]
    private static partial Regex AmountPattern();

    [GeneratedRegex(@"\b(\d{1,2})/(\d{1,2})/(\d{4})\b")]
    private static partial Regex DatePattern();

    public static IReadOnlyList<string> Unverified(string draft, IEnumerable<JsonElement> evidence,
        IEnumerable<DateOnly> alsoAllowed)
    {
        var numbers = new HashSet<decimal>();
        var dates = new HashSet<DateOnly>(alsoAllowed);
        foreach (var element in evidence) Collect(element, numbers, dates);
        var wrong = AmountPattern().Matches(draft).Select(m => m.Value).Where(text => !numbers.Contains(Amount(text)));
        var wrongDates = DatePattern().Matches(draft).Where(m => !IsAllowedDate(m, dates)).Select(m => m.Value);
        return wrong.Concat(wrongDates).ToList();
    }

    private static decimal Amount(string text) =>
        decimal.Parse(text.Replace(".", "").Replace(",", ""), CultureInfo.InvariantCulture);

    private static void AddAmounts(string text, HashSet<decimal> numbers)
    {
        foreach (Match match in AmountPattern().Matches(text)) numbers.Add(Amount(match.Value));
    }

    private static bool IsAllowedDate(Match match, HashSet<DateOnly> dates) =>
        int.TryParse(match.Groups[1].Value, out var day) && int.TryParse(match.Groups[2].Value, out var month)
        && int.TryParse(match.Groups[3].Value, out var year) && month is >= 1 and <= 12
        && day >= 1 && day <= DateTime.DaysInMonth(year, month) && dates.Contains(new DateOnly(year, month, day));

    private static void Collect(JsonElement element, HashSet<decimal> numbers, HashSet<DateOnly> dates)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject()) Collect(property.Value, numbers, dates);
                break;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray()) Collect(item, numbers, dates);
                break;
            case JsonValueKind.Number when element.TryGetDecimal(out var number):
                numbers.Add(number);
                break;
            case JsonValueKind.String:
                // Amounts already written in a sentence (a change summary, a finding) count as given too.
                AddAmounts(element.GetString()!, numbers);
                AddDates(element.GetString()!, dates);
                break;
        }
    }

    /// <summary>An instant counts for both its UTC and its Vietnam calendar day: drafts speak Vietnam time.</summary>
    private static void AddDates(string text, HashSet<DateOnly> dates)
    {
        if (DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
            dates.Add(day);
        else if (DateTime.TryParse(text, CultureInfo.InvariantCulture,
                     DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var instant))
        {
            dates.Add(DateOnly.FromDateTime(instant));
            dates.Add(VietnamClock.ToVietnamDate(instant));
        }
    }
}
