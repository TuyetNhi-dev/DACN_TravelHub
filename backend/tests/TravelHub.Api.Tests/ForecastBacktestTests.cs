using TravelHub.Api.Features.Forecast;

namespace TravelHub.Api.Tests;

/// <summary>
/// The evaluation: error metrics with hand-checked numbers, and a rolling-origin backtest that only learns from
/// departures that had already left at the origin.
/// </summary>
public sealed class ForecastBacktestTests
{
    private static readonly DateOnly Start = new(2026, 1, 1);

    private static BacktestCase Case(double actual, double predicted, int low, int high, int min = 7) =>
        new(ForecastMethods.Pickup, 14, actual, predicted, low, high, predicted < min, actual < min);

    private static readonly BacktestCase[] Cases =
        [Case(10, 12, 9, 13), Case(0, 1, 0, 2), Case(5, 5, 6, 7), Case(8, 6, 5, 9)];

    [Fact]
    public void Mae_rmse_and_mape_leave_zero_finals_out_of_mape()
    {
        var metrics = ForecastMetrics.Summarise(Cases);

        Assert.Equal(1.25, metrics.Mae, 6);   // (2 + 1 + 0 + 2) / 4
        Assert.Equal(1.5, metrics.Rmse, 6);   // √((4 + 1 + 0 + 4) / 4)
        Assert.Equal(15, metrics.Mape!.Value, 6); // (20% + 0% + 25%) / 3, the 0-final departure left out
        Assert.Equal(3, metrics.MapeCount);
    }

    [Fact]
    public void Coverage_and_shortage_precision_recall()
    {
        var metrics = ForecastMetrics.Summarise(Cases);

        Assert.Equal(0.75, metrics.Coverage!.Value, 6); // 5 is outside [6, 7]
        Assert.Equal(2.0 / 3, metrics.Precision!.Value, 6); // flagged 1, 5, 6: two were really short
        Assert.Equal(1, metrics.Recall!.Value, 6);
        Assert.Equal(2, metrics.ActualShort);
    }

    [Fact]
    public void Precision_is_unknown_when_nothing_was_flagged()
    {
        var metrics = ForecastMetrics.Summarise([Case(10, 12, 9, 13)]);
        Assert.Null(metrics.Precision);
        Assert.Null(metrics.Recall);
    }

    private static DepartureCurve Curve(DateOnly date, int final, int paidAt14) => new(1, "SOUTH", 3, date, 30, 10,
        [new CurvePoint(90, 0), new CurvePoint(14, paidAt14), new CurvePoint(0, final)], true);

    [Fact]
    public void The_backtest_never_learns_from_departures_that_had_not_left_at_the_origin()
    {
        var history = Enumerable.Range(0, 12).Select(i => Curve(Start.AddDays(7 * i), 10, 5)).ToList();
        var tested = Curve(Start.AddDays(120), 12, 6);
        // Leaves after the origin of the tested one (120 − 14 days): a huge pickup that must not leak in.
        var later = Curve(Start.AddDays(110), 30, 0);
        var backtest = new Backtester(new DemandForecaster(new NoSeason()));

        var cases = backtest.Run([.. history, tested, later], [14], [ForecastMethods.Pickup], Start.AddDays(115));

        var only = Assert.Single(cases);
        Assert.Equal(12, only.Actual);
        Assert.Equal(11, only.Predicted); // 6 paid + the pickup of 5 learned before the origin
    }

    [Fact]
    public void A_departure_without_enough_history_at_its_origin_is_skipped()
    {
        var cases = new Backtester(new DemandForecaster(new NoSeason()))
            .Run([Curve(Start, 10, 5), Curve(Start.AddDays(30), 10, 5)], [14], ForecastMethods.All, Start.AddDays(1));
        Assert.Empty(cases);
    }

    [Fact]
    public void The_table_compares_methods_per_mark_and_names_the_best_by_mae()
    {
        var cases = new[]
        {
            new BacktestCase(ForecastMethods.Naive, 14, 10, 14, 9, 15, false, false),
            new BacktestCase(ForecastMethods.Pickup, 14, 10, 11, 9, 12, false, false),
        };
        var rows = ForecastMetrics.Table(cases);

        Assert.Equal([ForecastMethods.Naive, ForecastMethods.Pickup], rows.Select(r => r.Method));
        Assert.Equal(ForecastMethods.Pickup, ForecastMetrics.BestByMae(rows, 14));
    }

    private sealed class NoSeason : ISeasonalForecaster
    {
        public IReadOnlyList<double> Forecast(IReadOnlyList<double> series, int horizon) =>
            Enumerable.Repeat(series.Average(), horizon).ToList();
    }
}
