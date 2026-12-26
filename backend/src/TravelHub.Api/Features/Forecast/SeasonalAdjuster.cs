using Microsoft.ML;
using Microsoft.ML.Transforms.TimeSeries;

namespace TravelHub.Api.Features.Forecast;

/// <summary>Forecasts the next values of a weekly series (SSA in production, a fixed season in tests).</summary>
public interface ISeasonalForecaster
{
    IReadOnlyList<double> Forecast(IReadOnlyList<double> series, int horizon);
}

/// <summary>
/// Pickup scaled by the season: SSA forecasts the weekly demand of the region; the factor is the forecast for the
/// departure's week over the series mean, kept within [0.5, 1.5] so one odd week cannot swing the forecast.
/// </summary>
public static class SeasonalAdjuster
{
    /// <summary>Two years of weeks: two full yearly cycles for SSA to learn from.</summary>
    public const int SeriesWeeks = 104;
    public const int MaxHorizonWeeks = 52;
    public const double MinFactor = 0.5;
    public const double MaxFactor = 1.5;
    private const int DaysPerWeek = 7;

    public static double Factor(double forecast, double mean) =>
        mean <= 0 ? 1 : Math.Clamp(forecast / mean, MinFactor, MaxFactor);

    /// <summary>Weeks from the end of the series to the departure, at least one.</summary>
    public static int WeeksAhead(DateOnly today, DateOnly departure) =>
        Math.Max(1, (int)Math.Ceiling((departure.DayNumber - today.DayNumber) / (double)DaysPerWeek));

    /// <summary>Mean final guests of the departures that left in each of the last <paramref name="weeks"/> weeks,
    /// oldest first; a week without departures takes the overall mean (SSA needs no gaps).</summary>
    public static double[] WeeklySeries(IEnumerable<DepartureCurve> curves, DateOnly today, int weeks)
    {
        var byWeek = curves.Select(c => (Week: (today.DayNumber - c.DepartureDate.DayNumber) / DaysPerWeek, c.Final))
            .Where(x => x.Week >= 0 && x.Week < weeks).ToList();
        var mean = byWeek.Count == 0 ? 0 : byWeek.Average(x => x.Final);
        return Enumerable.Range(0, weeks).Select(i => weeks - 1 - i)
            .Select(week => byWeek.Where(x => x.Week == week).Select(x => (double)x.Final).DefaultIfEmpty(mean).Average())
            .ToArray();
    }
}

/// <summary>
/// SSA through ML.NET (ForecastBySsa) when Intel MKL loads (Windows, Linux, Intel Macs); otherwise the managed SSA
/// below, same algorithm. ML.NET's SSA cannot run on Apple Silicon: MKL has no arm64 build.
/// </summary>
public sealed class SsaSeasonalForecaster : ISeasonalForecaster
{
    /// <summary>Half a year: long enough for the yearly sine pair, short enough for two years of data.</summary>
    public const int WindowWeeks = 26;

    public static string Engine => MlNetSsaForecaster.IsSupported ? "ML.NET ForecastBySsa" : "SSA (C# thuần)";

    public IReadOnlyList<double> Forecast(IReadOnlyList<double> series, int horizon) => MlNetSsaForecaster.IsSupported
        ? new MlNetSsaForecaster().Forecast(series, horizon)
        : ManagedSsa.Forecast(series, WindowWeeks, horizon);
}

/// <summary>Singular Spectrum Analysis with ML.NET (Microsoft.ML.TimeSeries, ForecastBySsa).</summary>
public sealed class MlNetSsaForecaster : ISeasonalForecaster
{
    private sealed class Week
    {
        public float Value { get; set; }
    }

    private sealed class Prediction
    {
        public float[] Forecast { get; set; } = [];
    }

    private static readonly Lazy<bool> Supported = new(Probe);

    /// <summary>False where ML.NET's native MKL library cannot load (checked once per process).</summary>
    public static bool IsSupported => Supported.Value;

    public IReadOnlyList<double> Forecast(IReadOnlyList<double> series, int horizon)
    {
        var ml = new MLContext(seed: 0);
        var data = ml.Data.LoadFromEnumerable(series.Select(v => new Week { Value = (float)v }));
        var pipeline = ml.Forecasting.ForecastBySsa(nameof(Prediction.Forecast), nameof(Week.Value),
            windowSize: SsaSeasonalForecaster.WindowWeeks, seriesLength: series.Count, trainSize: series.Count,
            horizon: horizon);
        var engine = pipeline.Fit(data).CreateTimeSeriesEngine<Week, Prediction>(ml);
        return engine.Predict().Forecast.Select(v => (double)v).ToList();
    }

    private static bool Probe()
    {
        try
        {
            new MlNetSsaForecaster().Forecast(Enumerable.Range(0, 60).Select(i => (double)(i % 7)).ToList(), 1);
            return true;
        }
        catch (Exception error) when (error is DllNotFoundException or TypeInitializationException
                                          or EntryPointNotFoundException or BadImageFormatException)
        {
            return false;
        }
    }
}
