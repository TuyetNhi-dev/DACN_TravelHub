using TravelHub.Api.Common.Errors;

namespace TravelHub.Api.Features.Weather;

public static class WeatherIcons
{
    public const string Clear = "clear";
    public const string PartlyCloudy = "partly-cloudy";
    public const string Cloudy = "cloudy";
    public const string Fog = "fog";
    public const string Drizzle = "drizzle";
    public const string Rain = "rain";
    public const string Snow = "snow";
    public const string Thunderstorm = "thunderstorm";
}

/// <summary>Pure decisions of the weather feature: forecast or monthly average, icons, averages.</summary>
public static class WeatherRules
{
    /// <summary>Open-Meteo forecasts 16 days, today included.</summary>
    public const int ForecastDays = 16;
    public const int MaxSpanDays = 31;
    /// <summary>Past years averaged for a month beyond the forecast.</summary>
    public const int AverageYears = 3;
    public const decimal RainyDayMillimetres = 1m;
    private const int RainyMonthPercent = 50;
    private const int ShowersMonthPercent = 25;

    public static (DateOnly From, DateOnly To) ValidateRange(DateOnly from, DateOnly? to)
    {
        var end = to ?? from;
        if (end < from) throw ApiException.BadRequest("Ngày kết thúc phải sau ngày bắt đầu.");
        if (end.DayNumber - from.DayNumber >= MaxSpanDays)
            throw ApiException.BadRequest($"Chỉ xem thời tiết tối đa {MaxSpanDays} ngày.");
        return (from, end);
    }

    /// <summary>
    /// Daily when the trip starts inside the forecast (days past it are dropped), monthly when it starts later,
    /// null when it is already over.
    /// </summary>
    public static (string Mode, DateOnly From, DateOnly To)? Plan(DateOnly today, DateOnly from, DateOnly to)
    {
        if (to < today) return null;
        var lastForecast = today.AddDays(ForecastDays - 1);
        if (from > lastForecast) return (WeatherModes.Monthly, from, to);
        return (WeatherModes.Daily, from < today ? today : from, to > lastForecast ? lastForecast : to);
    }

    /// <summary>
    /// The <see cref="AverageYears"/> latest years in which <paramref name="month"/> is fully in the archive, which
    /// lags about five days behind today (a week is allowed).
    /// </summary>
    public static (int FromYear, int ToYear) AverageYearsFor(DateOnly today, int month)
    {
        var toYear = today.Year - 1;
        if (new DateOnly(toYear, month, 1).AddMonths(1).AddDays(ArchiveLagDays) > today) toYear--;
        return (toYear - AverageYears + 1, toYear);
    }

    private const int ArchiveLagDays = 7;

    /// <summary>WMO weather interpretation codes (the "weather_code" Open-Meteo returns).</summary>
    public static (string Icon, string Summary) Describe(int? code) => code switch
    {
        0 => (WeatherIcons.Clear, "Trời quang"),
        1 or 2 => (WeatherIcons.PartlyCloudy, "Có mây"),
        3 => (WeatherIcons.Cloudy, "Nhiều mây"),
        45 or 48 => (WeatherIcons.Fog, "Sương mù"),
        >= 51 and <= 57 => (WeatherIcons.Drizzle, "Mưa phùn"),
        (>= 61 and <= 67) or (>= 80 and <= 82) => (WeatherIcons.Rain, "Có mưa"),
        (>= 71 and <= 77) or 85 or 86 => (WeatherIcons.Snow, "Có tuyết"),
        >= 95 and <= 99 => (WeatherIcons.Thunderstorm, "Có giông"),
        _ => (WeatherIcons.Cloudy, "Không rõ"),
    };

    public static WeatherDayDto ToDay(WeatherDayRow row)
    {
        var (icon, summary) = Describe(row.Code);
        return new WeatherDayDto(row.Date, Round(row.TempMax), Round(row.TempMin), row.RainChance, icon, summary);
    }

    /// <summary>Null when the sample has no usable day (Open-Meteo answered with empty values).</summary>
    public static WeatherMonthDto? Average(int month, int fromYear, int toYear, IReadOnlyList<WeatherDayRow> days)
    {
        var usable = days.Where(d => d.TempMax is not null && d.TempMin is not null).ToList();
        if (usable.Count == 0) return null;
        var rainy = usable.Count(d => d.Precipitation >= RainyDayMillimetres);
        var percent = (int)Math.Round(100m * rainy / usable.Count, MidpointRounding.AwayFromZero);
        var (icon, summary) = percent >= RainyMonthPercent ? (WeatherIcons.Rain, "Thường có mưa")
            : percent >= ShowersMonthPercent ? (WeatherIcons.PartlyCloudy, "Đôi khi có mưa")
            : (WeatherIcons.Clear, "Ít mưa");
        return new WeatherMonthDto(month, fromYear, toYear, Round(usable.Average(d => d.TempMax!.Value))!.Value,
            Round(usable.Average(d => d.TempMin!.Value))!.Value, percent, icon, summary);
    }

    private static decimal? Round(decimal? value) =>
        value is { } number ? Math.Round(number, 0, MidpointRounding.AwayFromZero) : null;
}
