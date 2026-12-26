namespace TravelHub.Api.Features.Forecast;

/// <summary>One backtest forecast: method, mark (days before), the real final and what was predicted then.</summary>
public sealed record BacktestCase(string Method, int Mark, double Actual, double Predicted, int? Low, int? High,
    bool PredictedShort, bool ActualShort);

/// <param name="Mape">Percent; departures with a final of 0 are left out (<see cref="MapeCount"/> kept).</param>
/// <param name="Coverage">Share of finals inside the 10%–90% interval (ideal ≈ 0.8).</param>
/// <param name="Precision">Of the departures forecast short (under min_guests), the share really short; null when
/// none was forecast short. Recall: of those really short, the share forecast short; null when none was.</param>
public sealed record BacktestMetrics(string Method, int Mark, int Count, double Mae, double Rmse, double? Mape,
    int MapeCount, double? Coverage, double? Precision, double? Recall, int ActualShort);

/// <summary>
/// Rolling-origin backtest (Hyndman &amp; Athanasopoulos, ch. 5.10): for every past departure from
/// <c>testFrom</c>, stand at each mark (30, 14, 7 days before), forecast with only the departures that had left by
/// then, and compare with the real final.
/// </summary>
public sealed class Backtester(DemandForecaster forecaster)
{
    public static readonly IReadOnlyList<int> Marks = [30, 14, 7];

    public IReadOnlyList<BacktestCase> Run(IReadOnlyList<DepartureCurve> history, IReadOnlyList<int> marks,
        IReadOnlyList<string> methods, DateOnly testFrom)
    {
        var cases = new List<BacktestCase>();
        foreach (var curve in history.Where(c => c.DepartureDate >= testFrom).OrderBy(c => c.DepartureDate))
            foreach (var mark in marks)
            {
                var origin = curve.DepartureDate.AddDays(-mark);
                var target = new ForecastTarget(0, curve.TourId, curve.Region, curve.DurationDays, curve.DepartureDate,
                    curve.Capacity, curve.MinGuests, curve.PaidAt(mark));
                foreach (var method in methods)
                {
                    var result = forecaster.Forecast(target, history, method, origin);
                    if (result.Predicted is not { } predicted) continue;
                    cases.Add(new BacktestCase(method, mark, curve.Final, predicted, result.Low, result.High,
                        predicted < curve.MinGuests, curve.Final < curve.MinGuests));
                }
            }
        return cases;
    }
}

public static class ForecastMetrics
{
    private const double Percent = 100;

    public static BacktestMetrics Summarise(IReadOnlyList<BacktestCase> cases)
    {
        var errors = cases.Select(c => c.Actual - c.Predicted).ToList();
        var mape = cases.Where(c => c.Actual > 0).ToList();
        var banded = cases.Where(c => c.Low is not null && c.High is not null).ToList();
        var flagged = cases.Count(c => c.PredictedShort);
        var actualShort = cases.Count(c => c.ActualShort);
        var hits = cases.Count(c => c.PredictedShort && c.ActualShort);
        return new BacktestMetrics(cases.FirstOrDefault()?.Method ?? "", cases.FirstOrDefault()?.Mark ?? 0, cases.Count,
            errors.Average(Math.Abs), Math.Sqrt(errors.Average(e => e * e)),
            mape.Count == 0 ? null : Percent * mape.Average(c => Math.Abs(c.Actual - c.Predicted) / c.Actual), mape.Count,
            banded.Count == 0 ? null : banded.Count(c => c.Actual >= c.Low && c.Actual <= c.High) / (double)banded.Count,
            flagged == 0 ? null : hits / (double)flagged, actualShort == 0 ? null : hits / (double)actualShort,
            actualShort);
    }

    /// <summary>One row per mark (furthest first) and method (in <see cref="ForecastMethods.All"/> order).</summary>
    public static IReadOnlyList<BacktestMetrics> Table(IReadOnlyList<BacktestCase> cases) => cases
        .GroupBy(c => (c.Mark, c.Method))
        .OrderByDescending(g => g.Key.Mark)
        .ThenBy(g => ForecastMethods.All.ToList().IndexOf(g.Key.Method))
        .Select(g => Summarise(g.ToList())).ToList();

    public static string? BestByMae(IReadOnlyList<BacktestMetrics> rows, int mark) =>
        rows.Where(r => r.Mark == mark).OrderBy(r => r.Mae).FirstOrDefault()?.Method;
}
