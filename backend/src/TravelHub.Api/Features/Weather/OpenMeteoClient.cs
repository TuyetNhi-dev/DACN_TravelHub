using System.Globalization;
using System.Text.Json;

namespace TravelHub.Api.Features.Weather;

/// <summary>
/// Open-Meteo free API (no key; non-commercial use, under 10 000 calls a day; data CC BY 4.0, credited on the page).
/// Throws on HTTP errors, timeouts and unreadable answers; <see cref="WeatherService"/> decides what that means.
/// </summary>
public sealed class OpenMeteoClient(HttpClient http)
{
    public const string SourceName = "Open-Meteo.com";
    public const string SourceUrl = "https://open-meteo.com/";
    public const string LicenseUrl = "https://creativecommons.org/licenses/by/4.0/";
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(4);
    private const string ForecastUrl = "https://api.open-meteo.com/v1/forecast";
    private const string ArchiveUrl = "https://archive-api.open-meteo.com/v1/archive";
    // Daily values are cut at Vietnamese midnight, like every business date of the site.
    private const string TimeZone = "Asia%2FHo_Chi_Minh";
    private const string IsoDate = "yyyy-MM-dd";

    /// <summary>The whole forecast (<see cref="WeatherRules.ForecastDays"/> days from today).</summary>
    public Task<IReadOnlyList<WeatherDayRow>> ForecastAsync(WeatherPlace place, CancellationToken ct) =>
        GetDaysAsync($"{ForecastUrl}?{Point(place)}&forecast_days={WeatherRules.ForecastDays}"
            + "&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max", ct);

    /// <summary>Measured past days (reanalysis), for monthly averages.</summary>
    public Task<IReadOnlyList<WeatherDayRow>> HistoryAsync(WeatherPlace place, DateOnly from, DateOnly to,
        CancellationToken ct) =>
        GetDaysAsync($"{ArchiveUrl}?{Point(place)}&start_date={Iso(from)}&end_date={Iso(to)}"
            + "&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_sum", ct);

    private async Task<IReadOnlyList<WeatherDayRow>> GetDaysAsync(string url, CancellationToken ct)
    {
        using var response = await http.GetAsync(url, ct);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
        return Parse(document.RootElement);
    }

    /// <exception cref="JsonException">The answer has no daily arrays of matching length.</exception>
    public static IReadOnlyList<WeatherDayRow> Parse(JsonElement root)
    {
        if (!root.TryGetProperty("daily", out var daily) || !daily.TryGetProperty("time", out var time))
            throw new JsonException("Open-Meteo answer has no daily.time.");
        var dates = time.EnumerateArray()
            .Select(t => DateOnly.ParseExact(t.GetString()!, IsoDate, CultureInfo.InvariantCulture)).ToList();
        var code = Column(daily, "weather_code", dates.Count);
        var max = Column(daily, "temperature_2m_max", dates.Count);
        var min = Column(daily, "temperature_2m_min", dates.Count);
        var chance = Column(daily, "precipitation_probability_max", dates.Count);
        var rain = Column(daily, "precipitation_sum", dates.Count);
        return dates.Select((date, i) => new WeatherDayRow(date, (int?)code[i], max[i], min[i], (int?)chance[i],
            rain[i])).ToList();
    }

    /// <summary>A missing column reads as all-null; a column of another length is a broken answer.</summary>
    private static decimal?[] Column(JsonElement daily, string name, int length)
    {
        if (!daily.TryGetProperty(name, out var column)) return new decimal?[length];
        var values = column.EnumerateArray()
            .Select(v => v.ValueKind == JsonValueKind.Number ? v.GetDecimal() : (decimal?)null).ToArray();
        return values.Length == length ? values : throw new JsonException($"Open-Meteo {name} has a wrong length.");
    }

    private static string Point(WeatherPlace place) =>
        string.Create(CultureInfo.InvariantCulture,
            $"latitude={place.Latitude:0.####}&longitude={place.Longitude:0.####}&timezone={TimeZone}");

    private static string Iso(DateOnly date) => date.ToString(IsoDate, CultureInfo.InvariantCulture);
}
