using System.Globalization;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Common.Time;
using TravelHub.Api.Features.Bookings;

namespace TravelHub.Api.Features.AdminStats;

/// <summary>A reporting period: Vietnamese calendar days From..To, both included.</summary>
public sealed record StatsPeriod(DateOnly From, DateOnly To)
{
    public int Days => To.DayNumber - From.DayNumber + 1;
    public DateTime StartUtc => VietnamClock.StartOfDayUtc(From);
    public DateTime EndUtc => VietnamClock.StartOfDayUtc(To.AddDays(1));
}

/// <summary>Pure rules of the stats page: periods, buckets, the revenue formula and comparisons.</summary>
public static class AdminStatsRules
{
    public const int DefaultDays = 30;
    /// <summary>A year plus a leap day and some slack: "năm nay" and any custom range up to a year.</summary>
    public const int MaxDays = 400;
    /// <summary>Up to two months the chart shows days; longer periods show months.</summary>
    public const int MaxDailyDays = 62;
    public const int UpcomingDays = 14;
    /// <summary>Departures filled below this share are listed for staff to push.</summary>
    public const int LowFillPercent = 30;
    public const int TopTours = 10;
    public const int MaxLowFillRows = 20;
    public static readonly TimeSpan CacheFor = TimeSpan.FromSeconds(60);
    private const int Percent = 100;
    private const int Decimals = 1;

    /// <summary>The asked period (default: the last 30 days up to today), or 400 when it makes no sense.</summary>
    public static StatsPeriod Period(DateOnly? from, DateOnly? to, DateOnly today)
    {
        var end = to ?? today;
        var start = from ?? end.AddDays(1 - DefaultDays);
        var errors = new ValidationErrors();
        errors.AddIf(start > end, "from", "Ngày bắt đầu phải trước hoặc bằng ngày kết thúc.");
        errors.AddIf(end.DayNumber - start.DayNumber + 1 > MaxDays, "to", $"Khoảng thời gian tối đa {MaxDays} ngày.");
        errors.ThrowIfAny();
        return new StatsPeriod(start, end);
    }

    /// <summary>The same number of days right before the period, for the "so với kỳ trước" figures.</summary>
    public static StatsPeriod Previous(StatsPeriod period) =>
        new(period.From.AddDays(-period.Days), period.From.AddDays(-1));

    public static bool ByDay(StatsPeriod period) => period.Days <= MaxDailyDays;

    /// <summary>Every chart bucket in order ("yyyy-MM-dd" by day, "yyyy-MM" by month), empty ones too.</summary>
    public static IReadOnlyList<string> Buckets(StatsPeriod period)
    {
        if (ByDay(period))
            return Enumerable.Range(0, period.Days).Select(i => DayKey(period.From.AddDays(i))).ToList();
        var keys = new List<string>();
        for (var month = new DateOnly(period.From.Year, period.From.Month, 1); month <= period.To;
             month = month.AddMonths(1))
            keys.Add(month.ToString("yyyy-MM", CultureInfo.InvariantCulture));
        return keys;
    }

    /// <summary>MySQL DATE_FORMAT pattern giving the same keys as <see cref="Buckets"/>.</summary>
    public static string SqlBucketFormat(StatsPeriod period) => ByDay(period) ? "%Y-%m-%d" : "%Y-%m";

    /// <summary>
    /// Money kept: payments collected in the period minus refunds made in it (a refund is dated by its request).
    /// Not cut at zero: a period refunding more than it collected shows a negative figure.
    /// </summary>
    public static decimal NetRevenue(decimal collected, decimal refunded) => collected - refunded;

    /// <summary>Change against the previous period in percent; null without a base (previous zero).</summary>
    public static decimal? Change(decimal current, decimal previous) =>
        previous == 0 ? null : Math.Round((current - previous) / Math.Abs(previous) * Percent, Decimals);

    public static decimal? Share(int part, int whole) =>
        whole == 0 ? null : Math.Round((decimal)part / whole * Percent, Decimals);

    public static decimal? Average(decimal sum, int count) => count == 0 ? null : Math.Round(sum / count, 0);

    /// <summary>The service filter: empty means every service; anything else must be a known type.</summary>
    public static string? ServiceType(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var value = raw.Trim().ToLowerInvariant();
        return Bookings.ServiceType.All.Contains(value) ? value
            : throw ApiException.BadRequest("Loại dịch vụ không hợp lệ.");
    }

    private static string DayKey(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
