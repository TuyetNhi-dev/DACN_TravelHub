using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Common.Http;
using TravelHub.Api.Common.Time;

namespace TravelHub.Api.Features.Weather;

/// <summary>Weather by place name, for the assistant; an interface so its tool is tested without HTTP or MySQL.
/// </summary>
public interface IPlaceWeather
{
    /// <summary>Null when the place is unknown, has no coordinates, the date is past or Open-Meteo fails.</summary>
    Task<WeatherReportDto?> ForPlaceAsync(string place, DateOnly date, CancellationToken ct);
}

/// <summary>
/// Weather is a nice-to-have: any Open-Meteo failure (error, timeout, odd answer) is logged and gives null, so the
/// caller hides the box instead of failing the tour page. Answers are cached per place and day; failures are not.
/// </summary>
public sealed class WeatherService(OpenMeteoClient client, WeatherRepository repository, IMemoryCache cache,
    VietnamClock clock, ILogger<WeatherService> logger) : IPlaceWeather
{
    public static readonly TimeSpan ForecastCache = TimeSpan.FromHours(3);
    public static readonly TimeSpan AverageCache = TimeSpan.FromHours(24);
    private const string IsoDate = "yyyy-MM-dd";

    /// <summary>GET /api/tours/{id}/weather: the destination's weather over the chosen departure's days.</summary>
    public async Task<WeatherReportDto?> ForTourAsync(string id, string? from, string? to, CancellationToken ct)
    {
        var tourId = ResourceId.Parse(id, "id");
        var (start, end) = WeatherRules.ValidateRange(ParseDate(from, "from") ?? throw MissingFrom(),
            ParseDate(to, "to"));
        var destination = await repository.FindTourDestinationAsync(tourId, ct)
            ?? throw ApiException.NotFound("Không tìm thấy tour.");
        return destination.Place is { } place ? await ReportAsync(place, start, end, ct) : null;
    }

    public async Task<WeatherReportDto?> ForPlaceAsync(string place, DateOnly date, CancellationToken ct) =>
        await repository.FindPlaceAsync(place, ct) is { } found ? await ReportAsync(found, date, date, ct) : null;

    public async Task<WeatherReportDto?> ReportAsync(WeatherPlace place, DateOnly from, DateOnly to,
        CancellationToken ct)
    {
        if (WeatherRules.Plan(clock.Today, from, to) is not { } plan) return null;
        try
        {
            return plan.Mode == WeatherModes.Daily
                ? await DailyAsync(place, plan.From, plan.To, ct)
                : await MonthlyAsync(place, plan.From.Month, ct);
        }
        catch (Exception exception) when (IsUpstreamFailure(exception, ct))
        {
            logger.LogWarning(exception, "Open-Meteo failed for {Place}; the weather box is hidden.", place.Name);
            return null;
        }
    }

    private async Task<WeatherReportDto?> DailyAsync(WeatherPlace place, DateOnly from, DateOnly to,
        CancellationToken ct)
    {
        var key = $"weather:forecast:{Key(place)}:{clock.Today.ToString(IsoDate, CultureInfo.InvariantCulture)}";
        var forecast = await cache.GetOrCreateAsync(key, entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = ForecastCache;
            return client.ForecastAsync(place, ct);
        }) ?? [];
        var days = forecast.Where(d => d.Date >= from && d.Date <= to).Select(WeatherRules.ToDay).ToList();
        return days.Count == 0 ? null : Report(place, WeatherModes.Daily, days, null);
    }

    private async Task<WeatherReportDto?> MonthlyAsync(WeatherPlace place, int month, CancellationToken ct)
    {
        var (fromYear, toYear) = WeatherRules.AverageYearsFor(clock.Today, month);
        var key = $"weather:month:{Key(place)}:{month}:{toYear}";
        var average = await cache.GetOrCreateAsync(key, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = AverageCache;
            var years = await Task.WhenAll(Enumerable.Range(fromYear, toYear - fromYear + 1).Select(year =>
            {
                var first = new DateOnly(year, month, 1);
                return client.HistoryAsync(place, first, first.AddMonths(1).AddDays(-1), ct);
            }));
            return WeatherRules.Average(month, fromYear, toYear, years.SelectMany(days => days).ToList());
        });
        return average is null ? null : Report(place, WeatherModes.Monthly, [], average);
    }

    private static WeatherReportDto Report(WeatherPlace place, string mode, IReadOnlyList<WeatherDayDto> days,
        WeatherMonthDto? month) =>
        new(place.Name, mode, days, month, OpenMeteoClient.SourceName, OpenMeteoClient.SourceUrl,
            OpenMeteoClient.LicenseUrl);

    /// <summary>The caller's own cancellation is not a failure of Open-Meteo and must still propagate.</summary>
    private static bool IsUpstreamFailure(Exception exception, CancellationToken ct) => exception switch
    {
        HttpRequestException or JsonException or FormatException => true,
        OperationCanceledException => !ct.IsCancellationRequested,
        _ => false,
    };

    private static string Key(WeatherPlace place) =>
        string.Create(CultureInfo.InvariantCulture, $"{place.Latitude:0.####},{place.Longitude:0.####}");

    private static DateOnly? ParseDate(string? raw, string field)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        return DateOnly.TryParseExact(raw, IsoDate, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : throw new ApiValidationException(new Dictionary<string, string[]>
            {
                [field] = ["Ngày phải có dạng YYYY-MM-DD."],
            });
    }

    private static ApiValidationException MissingFrom() =>
        new(new Dictionary<string, string[]> { ["from"] = ["Thiếu ngày bắt đầu."] });
}
