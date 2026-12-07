namespace TravelHub.Api.Features.Weather;

/// <summary>Whether the report holds day-by-day forecasts or a past-years average of the month.</summary>
public static class WeatherModes
{
    public const string Daily = "daily";
    public const string Monthly = "monthly";
}

/// <summary>A place with coordinates (locations.latitude/longitude).</summary>
public sealed record WeatherPlace(string Name, decimal Latitude, decimal Longitude);

/// <summary>One day as Open-Meteo returns it; any value may be missing.</summary>
public sealed record WeatherDayRow(DateOnly Date, int? Code, decimal? TempMax, decimal? TempMin,
    int? RainChance, decimal? Precipitation);

/// <param name="Icon">One of <see cref="WeatherIcons"/>; the UI picks the picture.</param>
/// <param name="RainChance">Highest chance of rain that day, %.</param>
public sealed record WeatherDayDto(DateOnly Date, decimal? TempMax, decimal? TempMin, int? RainChance, string Icon,
    string Summary);

/// <param name="RainyDayPercent">Share of days with at least 1 mm of rain in the sampled years, %.</param>
public sealed record WeatherMonthDto(int Month, int FromYear, int ToYear, decimal TempMax, decimal TempMin,
    int RainyDayPercent, string Icon, string Summary);

/// <summary>Days for <see cref="WeatherModes.Daily"/>, Month for <see cref="WeatherModes.Monthly"/>.</summary>
public sealed record WeatherReportDto(string Place, string Mode, IReadOnlyList<WeatherDayDto> Days,
    WeatherMonthDto? Month, string SourceName, string SourceUrl, string LicenseUrl);
