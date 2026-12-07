using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TravelHub.Api.Configuration;
using TravelHub.Api.Data;
using TravelHub.Api.Features.Assistant;
using TravelHub.Api.Features.Weather;
using static TravelHub.Api.Tests.AssistantFakes;

namespace TravelHub.Api.Tests;

/// <summary>Forecast or monthly average, caching, Open-Meteo failures and the assistant tool. No network, no MySQL.
/// </summary>
public sealed class WeatherTests
{
    private static readonly WeatherPlace DaLat = new("Đà Lạt", 11.908263m, 108.457209m);

    [Fact]
    public void Trip_inside_the_16_day_forecast_is_daily_and_days_past_it_are_dropped()
    {
        Assert.Equal((WeatherModes.Daily, Today.AddDays(2), Today.AddDays(4)),
            WeatherRules.Plan(Today, Today.AddDays(2), Today.AddDays(4)));
        Assert.Equal((WeatherModes.Daily, Today.AddDays(14), Today.AddDays(15)),
            WeatherRules.Plan(Today, Today.AddDays(14), Today.AddDays(18)));
    }

    [Fact]
    public void Trip_starting_after_the_forecast_is_a_monthly_average_and_a_past_trip_has_none()
    {
        Assert.Equal(WeatherModes.Monthly, WeatherRules.Plan(Today, Today.AddDays(16), Today.AddDays(18))?.Mode);
        Assert.Null(WeatherRules.Plan(Today, Today.AddDays(-3), Today.AddDays(-1)));
    }

    [Fact]
    public void Average_uses_the_latest_three_complete_years_of_the_month()
    {
        Assert.Equal((2023, 2025), WeatherRules.AverageYearsFor(new DateOnly(2026, 12, 6), 2));
        // Early January: December of last year may not be in the archive yet.
        Assert.Equal((2022, 2024), WeatherRules.AverageYearsFor(new DateOnly(2026, 1, 3), 12));
    }

    [Fact]
    public void Range_longer_than_a_month_or_reversed_is_rejected()
    {
        Assert.Equal((Today, Today), WeatherRules.ValidateRange(Today, null));
        Assert.ThrowsAny<Exception>(() => WeatherRules.ValidateRange(Today, Today.AddDays(-1)));
        Assert.ThrowsAny<Exception>(() => WeatherRules.ValidateRange(Today, Today.AddDays(WeatherRules.MaxSpanDays)));
    }

    [Theory]
    [InlineData(0, WeatherIcons.Clear)]
    [InlineData(2, WeatherIcons.PartlyCloudy)]
    [InlineData(63, WeatherIcons.Rain)]
    [InlineData(81, WeatherIcons.Rain)]
    [InlineData(96, WeatherIcons.Thunderstorm)]
    [InlineData(null, WeatherIcons.Cloudy)]
    public void Weather_codes_map_to_icons(int? code, string icon) =>
        Assert.Equal(icon, WeatherRules.Describe(code).Icon);

    [Fact]
    public void Monthly_average_rounds_temperatures_and_counts_rainy_days()
    {
        var days = new[]
        {
            new WeatherDayRow(new(2025, 2, 1), 3, 24.4m, 15.6m, null, 0m),
            new WeatherDayRow(new(2025, 2, 2), 61, 22.4m, 14.4m, null, 5m),
            new WeatherDayRow(new(2025, 2, 3), null, null, null, null, null),
        };
        var month = WeatherRules.Average(2, 2023, 2025, days)!;
        Assert.Equal((23m, 15m, 50, WeatherIcons.Rain), (month.TempMax, month.TempMin, month.RainyDayPercent,
            month.Icon));
        Assert.Null(WeatherRules.Average(2, 2023, 2025, [days[2]]));
    }

    [Fact]
    public async Task Forecast_is_daily_and_served_from_cache_on_the_next_request()
    {
        var handler = new FakeOpenMeteo(_ => Ok(ForecastJson()));
        var service = WeatherServiceWith(handler);

        var first = await service.ReportAsync(DaLat, Today.AddDays(1), Today.AddDays(3), CancellationToken.None);
        var second = await service.ReportAsync(DaLat, Today.AddDays(2), Today.AddDays(2), CancellationToken.None);

        Assert.Equal(WeatherModes.Daily, first!.Mode);
        Assert.Equal([Today.AddDays(1), Today.AddDays(2), Today.AddDays(3)], first.Days.Select(d => d.Date));
        Assert.Equal((27m, 18m, 40, WeatherIcons.Rain), (first.Days[0].TempMax, first.Days[0].TempMin,
            first.Days[0].RainChance, first.Days[0].Icon));
        Assert.Equal(OpenMeteoClient.SourceUrl, first.SourceUrl);
        Assert.Single(second!.Days);
        Assert.Single(handler.Urls);
        Assert.Contains("api.open-meteo.com/v1/forecast", handler.Urls[0]);
        Assert.Contains("latitude=11.9083", handler.Urls[0]);
    }

    [Fact]
    public async Task Far_trip_averages_the_month_over_three_archive_years_once()
    {
        var handler = new FakeOpenMeteo(url => Ok(ArchiveJson(url)));
        var service = WeatherServiceWith(handler);
        var february = new DateOnly(2027, 2, 10);

        var report = await service.ReportAsync(DaLat, february, february.AddDays(2), CancellationToken.None);
        await service.ReportAsync(DaLat, february.AddDays(5), february.AddDays(5), CancellationToken.None);

        Assert.Equal(WeatherModes.Monthly, report!.Mode);
        Assert.Empty(report.Days);
        Assert.Equal((2, 2023, 2025, 25m), (report.Month!.Month, report.Month.FromYear, report.Month.ToYear,
            report.Month.TempMax));
        Assert.Equal(3, handler.Urls.Count);
        Assert.All(handler.Urls, url => Assert.Contains("archive-api.open-meteo.com", url));
        Assert.Contains(handler.Urls, url => url.Contains("start_date=2024-02-01&end_date=2024-02-29"));
    }

    [Fact]
    public async Task Server_error_hides_the_box_and_is_not_cached()
    {
        var fail = true;
        var handler = new FakeOpenMeteo(_ => fail ? new HttpResponseMessage(HttpStatusCode.InternalServerError)
            : Ok(ForecastJson()));
        var service = WeatherServiceWith(handler);

        Assert.Null(await service.ReportAsync(DaLat, Today, Today, CancellationToken.None));
        fail = false;
        Assert.NotNull(await service.ReportAsync(DaLat, Today, Today, CancellationToken.None));
        Assert.Equal(2, handler.Urls.Count);
    }

    [Fact]
    public async Task Broken_answer_hides_the_box()
    {
        const string missingCodes = """{"daily":{"time":["2026-12-06"],"weather_code":[]}}""";
        var service = WeatherServiceWith(new FakeOpenMeteo(_ => Ok(missingCodes)));
        Assert.Null(await service.ReportAsync(DaLat, Today, Today, CancellationToken.None));
    }

    [Fact]
    public async Task Timeout_hides_the_box_but_a_cancelled_request_still_cancels()
    {
        var hanging = new FakeOpenMeteo(_ => throw new InvalidOperationException("unused"), hang: true);
        var service = WeatherServiceWith(hanging, TimeSpan.FromMilliseconds(100));
        Assert.Null(await service.ReportAsync(DaLat, Today, Today, CancellationToken.None));

        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            WeatherServiceWith(hanging).ReportAsync(DaLat, Today, Today, cancelled.Token));
    }

    [Fact]
    public void Destination_without_coordinates_has_no_place()
    {
        Assert.Null(new TourDestinationRow("Côn Đảo", null, 106.6m).Place);
        Assert.Equal(DaLat, new TourDestinationRow("Đà Lạt", DaLat.Latitude, DaLat.Longitude).Place);
    }

    [Fact]
    public async Task Assistant_tool_returns_the_report_and_credits_open_meteo()
    {
        var weather = new FakeWeather
        {
            Report = new("Đà Lạt", WeatherModes.Monthly, [],
                new WeatherMonthDto(2, 2023, 2025, 25m, 14m, 10, WeatherIcons.Clear, "Ít mưa"),
                OpenMeteoClient.SourceName, OpenMeteoClient.SourceUrl, OpenMeteoClient.LicenseUrl),
        };
        var model = new ScriptedProvider([
            Returns(Calls(Call(AssistantToolbox.WeatherForecast, new { location = "Đà Lạt", date = "2027-02-10" }))),
            Returns(Text("Tham khảo.")),
        ]);

        var reply = await Service(model, new FakeCatalog([]), weather: weather)
            .ChatAsync(new("Đà Lạt tháng 2 có lạnh không?", null), CancellationToken.None);

        var result = Assert.IsType<AiToolResultMessage>(model.Requests[1].Messages[^1]).Result;
        Assert.Equal(WeatherModes.Monthly, result.GetProperty("mode").GetString());
        Assert.Contains("tham khảo", result.GetProperty("note").GetString());
        Assert.Equal([("Đà Lạt", new DateOnly(2027, 2, 10))], weather.Lookups);
        Assert.Contains(reply.Sources, s => s.Url == OpenMeteoClient.SourceUrl);
    }

    [Theory]
    [InlineData("Đà Lạt", "2026-12-01")]
    [InlineData("Đà Lạt", "10/02/2027")]
    [InlineData("Nơi không có", "2026-12-10")]
    public async Task Assistant_tool_reports_past_dates_bad_dates_and_unknown_places_as_errors(string place,
        string date)
    {
        var model = new ScriptedProvider([
            Returns(Calls(Call(AssistantToolbox.WeatherForecast, new { location = place, date }))),
            Returns(Text("Xin lỗi.")),
        ]);
        await Service(model, new FakeCatalog([]), weather: new FakeWeather())
            .ChatAsync(new("Thời tiết?", null), CancellationToken.None);

        var result = Assert.IsType<AiToolResultMessage>(model.Requests[1].Messages[^1]).Result;
        Assert.True(result.TryGetProperty("error", out _));
    }

    private static WeatherService WeatherServiceWith(FakeOpenMeteo handler, TimeSpan? timeout = null)
    {
        var http = new HttpClient(handler) { Timeout = timeout ?? OpenMeteoClient.Timeout };
        // The repository is never reached by ReportAsync; it only needs to exist.
        var repository = new WeatherRepository(new MySqlConnectionFactory(Options.Create(new DatabaseOptions())));
        return new WeatherService(new OpenMeteoClient(http), repository, new MemoryCache(new MemoryCacheOptions()),
            Clock(), NullLogger<WeatherService>.Instance);
    }

    private static HttpResponseMessage Ok(string json) =>
        new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private static string ForecastJson()
    {
        var dates = Enumerable.Range(0, WeatherRules.ForecastDays).Select(i => Iso(Today.AddDays(i))).ToList();
        return JsonSerializer.Serialize(new
        {
            daily = new
            {
                time = dates,
                weather_code = dates.Select(_ => 61),
                temperature_2m_max = dates.Select(_ => 26.6),
                temperature_2m_min = dates.Select(_ => 17.5),
                precipitation_probability_max = dates.Select(_ => 40),
            },
        });
    }

    /// <summary>Every day of the requested range at 25/14 °C, dry.</summary>
    private static string ArchiveJson(string url)
    {
        string Param(string name) => url.Split('&', '?').First(p => p.StartsWith(name + "="))[(name.Length + 1)..];
        var from = DateOnly.Parse(Param("start_date"), CultureInfo.InvariantCulture);
        var to = DateOnly.Parse(Param("end_date"), CultureInfo.InvariantCulture);
        var dates = Enumerable.Range(0, to.DayNumber - from.DayNumber + 1).Select(i => Iso(from.AddDays(i))).ToList();
        return JsonSerializer.Serialize(new
        {
            daily = new
            {
                time = dates, weather_code = dates.Select(_ => 1), temperature_2m_max = dates.Select(_ => 25.0),
                temperature_2m_min = dates.Select(_ => 14.0), precipitation_sum = dates.Select(_ => 0.0),
            },
        });
    }

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private sealed class FakeOpenMeteo(Func<string, HttpResponseMessage> answer, bool hang = false)
        : HttpMessageHandler
    {
        public List<string> Urls { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken ct)
        {
            var url = request.RequestUri!.ToString();
            lock (Urls) Urls.Add(url);
            if (hang) await Task.Delay(Timeout.Infinite, ct);
            return answer(url);
        }
    }
}
