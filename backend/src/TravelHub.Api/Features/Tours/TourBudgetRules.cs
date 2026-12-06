using System.Globalization;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Features.Bookings;

namespace TravelHub.Api.Features.Tours;

/// <summary>Raw query of GET /api/tours/budget; strings so a bad value gets a Vietnamese 400, not a binding error.
/// </summary>
public sealed record TourBudgetQuery(string? Budget, string? Adults, string? Children, string? Infants,
    string? Departure, string? Month, string? Q = null);

/// <summary>A checked budget search. Month is the first day of the month, or null for any month. Text is the
/// normalized destination or tour name (as /api/tours "q"), or null.</summary>
public sealed record TourBudgetSearch(decimal Budget, int Adults, int Children, int Infants, string? Region,
    DateOnly? Month, string? Text = null)
{
    /// <summary>Seats the party takes: infants sit with an adult (BookingPricing quantity).</summary>
    public int Seats => Adults + Children;
}

/// <summary>One bookable departure with what pricing and ranking need.</summary>
public sealed record BudgetDepartureRow(ulong TourId, string DepartureId, DateOnly DepartureDate, string City,
    int SeatsLeft, int DurationDays, decimal AdultPrice, decimal? ChildPrice, decimal? InfantPrice);

/// <summary>The departure chosen for one tour. Difference = budget − total (negative when over budget).</summary>
public sealed record BudgetPick(BudgetDepartureRow Departure, decimal Total, decimal Difference, string Reason);

public sealed record BudgetRanking(IReadOnlyList<BudgetPick> Fits, IReadOnlyList<BudgetPick> Stretch);

/// <summary>
/// "Gợi ý tour theo ngân sách": which departures a party can afford, priced with the booking formula
/// (<see cref="BookingPricing.ForTour"/>) and without any promotion. Pure, so it is unit-tested.
/// </summary>
public static class TourBudgetRules
{
    public const decimal MinBudget = 500_000;
    public const decimal MaxBudget = 500_000_000;
    public const int MaxFits = 8;
    public const int MaxStretch = 3;
    /// <summary>"Thêm chút nữa": at most this share over the budget.</summary>
    public const decimal StretchShare = 0.10m;
    public const int MaxMonthsAhead = TourSearchRules.MaxCalendarMonthsAhead;
    private static readonly CultureInfo Vietnamese = CultureInfo.GetCultureInfo("vi-VN");

    public static TourBudgetSearch Validate(TourBudgetQuery query, DateOnly today)
    {
        var errors = new ValidationErrors();
        var budget = ParseMoney(query.Budget);
        errors.AddIf(budget is not (>= MinBudget and <= MaxBudget), "budget",
            $"Ngân sách từ {Money(MinBudget)} đến {Money(MaxBudget)}.");
        var adults = ParseCount(query.Adults, 1);
        var children = ParseCount(query.Children, 0);
        var infants = ParseCount(query.Infants, 0);
        errors.AddIf(adults is null or < 1, "adults", "Cần ít nhất 1 người lớn.");
        errors.AddIf(children is null or < 0, "children", "Số trẻ em không hợp lệ.");
        errors.AddIf(infants is null or < 0 || infants > adults, "infants", "Mỗi người lớn đi kèm tối đa 1 em bé.");
        errors.AddIf(adults + children > BookingLimits.MaxTourTravelers, "adults",
            $"Mỗi đơn tối đa {BookingLimits.MaxTourTravelers} khách (người lớn và trẻ em).");
        var region = string.IsNullOrWhiteSpace(query.Departure) ? null : query.Departure.Trim();
        errors.AddIf(region is not null && !DepartureRegions.IsValid(region), "departure",
            "Nơi khởi hành không hợp lệ.");
        var month = ParseMonth(query.Month);
        var firstMonth = new DateOnly(today.Year, today.Month, 1);
        errors.AddIf(!string.IsNullOrWhiteSpace(query.Month)
            && (month is null || month < firstMonth || month > firstMonth.AddMonths(MaxMonthsAhead)), "month",
            $"Tháng phải có dạng YYYY-MM, từ tháng này đến {MaxMonthsAhead} tháng tới.");
        var text = string.IsNullOrWhiteSpace(query.Q) ? null : query.Q.Trim();
        errors.AddIf(text?.Length > TourSearchRules.MaxQueryLength, "q",
            $"Điểm đến tối đa {TourSearchRules.MaxQueryLength} ký tự.");
        errors.ThrowIfAny();
        return new TourBudgetSearch(budget!.Value, adults!.Value, children!.Value, infants!.Value, region, month,
            text is null ? null : SearchText.Normalize(text));
    }

    /// <summary>
    /// Bookable for this party: in the future, enough seats, sells infants when the party has any, and in the asked
    /// region and month. Status "open" is filtered by the query that loads the rows.
    /// </summary>
    public static bool Fits(BudgetDepartureRow row, TourBudgetSearch search, DateOnly today) =>
        row.DepartureDate > today
        && row.SeatsLeft >= search.Seats
        && (search.Infants == 0 || row.InfantPrice is not null)
        && (search.Region is null || DepartureRegions.Contains(search.Region, row.City))
        && (search.Month is not { } month
            || (row.DepartureDate.Year == month.Year && row.DepartureDate.Month == month.Month));

    public static decimal Total(BudgetDepartureRow row, TourBudgetSearch search) =>
        BookingPricing.ForTour(row.AdultPrice, row.ChildPrice, search.Adults, search.Children, row.InfantPrice,
            search.Infants).Total;

    /// <summary>
    /// One departure per tour. Within budget: the one using most of it, then the longer trip, then the sooner date;
    /// up to <see cref="MaxFits"/> tours ranked the same way. Tours with nothing within budget may still be up to
    /// 10% over: the smallest overrun first, up to <see cref="MaxStretch"/>.
    /// </summary>
    public static BudgetRanking Rank(IEnumerable<BudgetDepartureRow> rows, TourBudgetSearch search, DateOnly today)
    {
        var priced = rows.Where(row => Fits(row, search, today))
            .Select(row => (Row: row, Total: Total(row, search)))
            .Where(item => item.Total <= search.Budget * (1 + StretchShare))
            .ToList();
        var fits = priced.Where(item => item.Total <= search.Budget)
            .OrderByDescending(item => item.Total).ThenByDescending(item => item.Row.DurationDays)
            .ThenBy(item => item.Row.DepartureDate).ThenBy(item => item.Row.TourId)
            .DistinctBy(item => item.Row.TourId)
            .Take(MaxFits)
            .Select(item => Pick(item.Row, item.Total, search, today))
            .ToList();
        var fitTours = priced.Where(item => item.Total <= search.Budget).Select(item => item.Row.TourId).ToHashSet();
        var stretch = priced.Where(item => item.Total > search.Budget && !fitTours.Contains(item.Row.TourId))
            .OrderBy(item => item.Total).ThenByDescending(item => item.Row.DurationDays)
            .ThenBy(item => item.Row.DepartureDate).ThenBy(item => item.Row.TourId)
            .DistinctBy(item => item.Row.TourId)
            .Take(MaxStretch)
            .Select(item => Pick(item.Row, item.Total, search, today))
            .ToList();
        return new BudgetRanking(fits, stretch);
    }

    /// <summary>"2 người lớn + 1 trẻ em + 1 em bé".</summary>
    public static string PartyLabel(TourBudgetSearch search)
    {
        var parts = new List<string> { $"{search.Adults} người lớn" };
        if (search.Children > 0) parts.Add($"{search.Children} trẻ em");
        if (search.Infants > 0) parts.Add($"{search.Infants} em bé");
        return string.Join(" + ", parts);
    }

    public static string Money(decimal amount) => amount.ToString("N0", Vietnamese) + " ₫";

    /// <summary>"26/12" this year, "10/01/2027" in another year.</summary>
    public static string DepartureLabel(DateOnly date, DateOnly today) =>
        date.ToString(date.Year == today.Year ? "dd/MM" : "dd/MM/yyyy", CultureInfo.InvariantCulture);

    private static BudgetPick Pick(BudgetDepartureRow row, decimal total, TourBudgetSearch search, DateOnly today)
    {
        var difference = search.Budget - total;
        var balance = difference >= 0
            ? $"còn dư {Money(difference)}"
            : $"vượt {Money(-difference)} ({(-difference / search.Budget).ToString("P1", Vietnamese)})";
        var date = DepartureLabel(row.DepartureDate, today);
        return new BudgetPick(row, total, difference,
            $"Tổng dự kiến {Money(total)} cho {PartyLabel(search)} · {balance} · khởi hành {date}");
    }

    /// <summary>Digits only after dropping the separators people type: "10.000.000", "10,000,000", "10 000 000".
    /// </summary>
    private static decimal? ParseMoney(string? raw)
    {
        var digits = (raw ?? "").Replace(".", "").Replace(",", "").Replace(" ", "").Trim();
        return digits.Length is > 0 and <= 12 && digits.All(char.IsAsciiDigit)
            ? decimal.Parse(digits, CultureInfo.InvariantCulture)
            : null;
    }

    private static int? ParseCount(string? raw, int fallback)
    {
        if (string.IsNullOrWhiteSpace(raw)) return fallback;
        return int.TryParse(raw.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var value)
            ? value
            : null;
    }

    private static DateOnly? ParseMonth(string? raw) =>
        DateOnly.TryParseExact((raw ?? "").Trim() + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var month)
            ? month
            : null;
}
