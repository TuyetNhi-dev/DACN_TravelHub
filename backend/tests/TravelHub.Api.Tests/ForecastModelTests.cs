using TravelHub.Api.Features.Forecast;

namespace TravelHub.Api.Tests;

/// <summary>
/// The three forecast methods, the interval and the shortage risk with hand-checked numbers
/// (docs/forecast-theory.md). Pure: no database; the SSA test runs ML.NET on a synthetic seasonal series.
/// </summary>
public sealed class ForecastModelTests
{
    private static readonly DateOnly Today = new(2026, 12, 26);

    private static DepartureCurve Curve(int final, int paidAt14, ulong tour = 1, string region = "SOUTH",
        int duration = 3, int daysAgo = 30) => new(tour, region, duration, Today.AddDays(-daysAgo), 20, 10,
        [new CurvePoint(90, 0), new CurvePoint(14, paidAt14), new CurvePoint(0, final)], true);

    [Fact]
    public void The_curve_is_a_step_read_at_the_latest_observation_not_after_the_day_asked()
    {
        var curve = new DepartureCurve(1, "SOUTH", 3, Today, 20, 10,
            [new CurvePoint(90, 0), new CurvePoint(30, 4), new CurvePoint(7, 9), new CurvePoint(0, 12)], true);

        Assert.Equal([0, 0, 4, 4, 9, 9, 12], new[] { 100, 45, 30, 20, 7, 3, 0 }.Select(curve.PaidAt));
        Assert.Equal(12, curve.Final);
    }

    [Fact]
    public void Naive_scales_by_selling_days_and_stops_at_capacity()
    {
        Assert.Equal(9, PickupModel.Naive(paidNow: 6, daysBefore: 30, capacity: 20)); // 6 × 90 / 60
        Assert.Equal(8, PickupModel.Naive(6, 30, capacity: 8));
        Assert.Equal(6, PickupModel.Naive(6, 0, 20));
        Assert.Null(PickupModel.Naive(6, ForecastRules.SalesWindowDays, 20));
    }

    [Fact]
    public void Additive_pickup_adds_the_mean_pickup_from_the_same_day_before_and_stops_at_capacity()
    {
        var reference = new[] { Curve(12, 6), Curve(10, 6), Curve(8, 2) }; // pickups 6, 4, 6
        var pickup = PickupModel.MeanPickup(reference, 14);

        Assert.Equal(16.0 / 3, pickup, 6);
        Assert.Equal(5 + 16.0 / 3, PickupModel.Additive(5, pickup, capacity: 20), 6);
        Assert.Equal(10, PickupModel.Additive(5, pickup, capacity: 10));
        // Leave-one-out for the interval: the first curve is predicted from the other two (pickups 4 and 6).
        Assert.Equal(5.0, PickupModel.MeanPickupWithout(reference, 14, reference[0]), 6);
        // Not an integer division: pickups 4 and 5 average 4.5.
        var odd = new[] { Curve(12, 6), Curve(10, 6), Curve(9, 4) };
        Assert.Equal(4.5, PickupModel.MeanPickupWithout(odd, 14, odd[0]), 6);
    }

    [Fact]
    public void The_reference_history_falls_back_from_the_tour_to_region_and_duration_then_to_everything()
    {
        var n = ForecastRules.MinSamples;
        IEnumerable<DepartureCurve> Many(int count, ulong tour, string region, int duration) =>
            Enumerable.Range(0, count).Select(i => Curve(10, 5, tour, region, duration, 20 + i));

        Assert.Equal(ForecastBasis.Tour, PickupModel.Reference([.. Many(n, 1, "SOUTH", 3)], 1, "SOUTH", 3)!.Value.Basis);
        var regional = PickupModel.Reference([.. Many(3, 1, "SOUTH", 3), .. Many(n, 2, "SOUTH", 3)], 1, "SOUTH", 3)!;
        Assert.Equal((ForecastBasis.RegionDuration, n + 3), (regional.Value.Basis, regional.Value.Curves.Count));
        var all = PickupModel.Reference([.. Many(3, 1, "SOUTH", 3), .. Many(n, 2, "NORTH", 5)], 1, "SOUTH", 3)!;
        Assert.Equal(ForecastBasis.All, all.Value.Basis);
        Assert.Null(PickupModel.Reference([.. Many(n - 1, 1, "SOUTH", 3)], 1, "SOUTH", 3));
    }

    [Fact]
    public void Quantiles_interpolate_between_order_statistics()
    {
        double[] values = [10, 1, 9, 2, 8, 3, 7, 4, 6, 5];
        Assert.Equal(1.9, ForecastRules.Quantile(values, 0.1), 6);
        Assert.Equal(9.1, ForecastRules.Quantile(values, 0.9), 6);
        Assert.Equal(5.5, ForecastRules.Quantile(values, 0.5), 6);
    }

    private static readonly double[] Residuals = [-4, -2, -1, 0, 0, 1, 2, 3, 5, 6];

    [Fact]
    public void The_interval_adds_the_10_and_90_percent_residuals_within_paid_now_and_capacity()
    {
        // 8 − 2.2 = 5.8 → 6 but 7 are already paid; 8 + 5.1 = 13.1 → 13 but only 12 seats.
        Assert.Equal((7, 12), ForecastRules.Interval(8, Residuals, paidNow: 7, capacity: 12));
        Assert.Equal((6, 13), ForecastRules.Interval(8, Residuals, paidNow: 0, capacity: 20));
    }

    [Fact]
    public void The_shortage_risk_is_the_share_of_past_errors_that_would_end_under_the_minimum()
    {
        Assert.Equal(0.6, ForecastRules.ShortageProbability(8, Residuals, minGuests: 10, paidNow: 0), 6);
        Assert.Equal(0.3, ForecastRules.ShortageProbability(8, Residuals, minGuests: 8, paidNow: 0), 6);
        Assert.Equal(0.1, ForecastRules.ShortageProbability(8, Residuals, minGuests: 6, paidNow: 0), 6);
        Assert.Equal(0, ForecastRules.ShortageProbability(8, Residuals, minGuests: 10, paidNow: 10));
        Assert.Equal([ForecastRisk.High, ForecastRisk.Medium, ForecastRisk.Low],
            new[] { 0.6, 0.3, 0.1 }.Select(ForecastRules.RiskLevel));
    }

    [Fact]
    public void The_seasonal_factor_is_the_forecast_over_the_mean_within_limits()
    {
        Assert.Equal(1.2, SeasonalAdjuster.Factor(12, 10), 6);
        Assert.Equal(SeasonalAdjuster.MaxFactor, SeasonalAdjuster.Factor(30, 10));
        Assert.Equal(SeasonalAdjuster.MinFactor, SeasonalAdjuster.Factor(2, 10));
        Assert.Equal(1, SeasonalAdjuster.Factor(5, 0));
        Assert.Equal(2, SeasonalAdjuster.WeeksAhead(Today, new DateOnly(2027, 1, 9)));
        Assert.Equal(1, SeasonalAdjuster.WeeksAhead(Today, Today.AddDays(2)));
    }

    [Fact]
    public void The_weekly_series_averages_finals_per_week_and_fills_empty_weeks_with_the_mean()
    {
        var curves = new[] { Curve(10, 5, daysAgo: 1), Curve(14, 5, daysAgo: 2), Curve(6, 5, daysAgo: 15) };
        var series = SeasonalAdjuster.WeeklySeries(curves, Today, weeks: 4);

        // Oldest first: weeks ending 4, 3, 2, 1 weeks back; days 1–2 ago share the last week, day 15 the third.
        Assert.Equal([10, 6, 10, 12], series);
    }

    private static List<double> YearlyCycle() => Enumerable.Range(0, SeasonalAdjuster.SeriesWeeks)
        .Select(w => 15 + 5 * Math.Sin(2 * Math.PI * w / 52)).ToList();

    [MklFact]
    public void MlNet_ssa_follows_a_yearly_cycle()
    {
        // 13 weeks after the end the cycle is at its peak (week 117 ≡ 13 of 52): about 20.
        Assert.InRange(new MlNetSsaForecaster().Forecast(YearlyCycle(), horizon: 13)[12], 18.5, 21.5);
    }

    [Fact]
    public void Managed_ssa_follows_a_yearly_cycle()
    {
        var forecast = ManagedSsa.Forecast(YearlyCycle(), SsaSeasonalForecaster.WindowWeeks, horizon: 39);

        // The continuation of 15 + 5·sin(2πw/52) from week 104: peak at +13, trough at +39.
        Assert.Equal(20, forecast[12], 1);
        Assert.Equal(10, forecast[38], 1);
        Assert.All(forecast.Select((value, h) => (value, h)),
            x => Assert.Equal(15 + 5 * Math.Sin(2 * Math.PI * (104 + x.h) / 52), x.value, 1));
    }

    [Fact]
    public void Managed_ssa_keeps_a_flat_series_flat()
    {
        var forecast = ManagedSsa.Forecast(Enumerable.Repeat(12.0, 60).ToList(), 10, horizon: 4);
        Assert.All(forecast, value => Assert.Equal(12, value, 6));
    }

    [Fact]
    public void The_symmetric_eigen_decomposition_is_exact_on_a_small_matrix()
    {
        var (values, vectors) = ManagedSsa.SymmetricEigen(new double[,] { { 2, 1 }, { 1, 2 } });

        Assert.Equal([3, 1], values.Select(v => Math.Round(v, 9)));
        Assert.Equal(Math.Abs(vectors[0, 0]), Math.Abs(vectors[1, 0]), 9); // (1, 1)/√2
    }

    [Fact]
    public void The_forecaster_gives_no_number_without_enough_history()
    {
        var target = new ForecastTarget(9, 1, "SOUTH", 3, Today.AddDays(14), 20, 10, PaidNow: 4);
        var result = new DemandForecaster(new FixedSeason(1)).Forecast(target, [Curve(10, 5)],
            ForecastMethods.Pickup, Today);

        Assert.Null(result.Predicted);
        Assert.Null(result.Risk);
        Assert.Equal(4, result.PaidNow);
    }

    [Fact]
    public void The_seasonal_method_scales_the_pickup_by_the_season()
    {
        var history = Enumerable.Range(0, ForecastRules.MinSamples).Select(i => Curve(12, 6, daysAgo: 20 + i)).ToList();
        var target = new ForecastTarget(9, 1, "SOUTH", 3, Today.AddDays(14), 20, 10, PaidNow: 4);
        var forecaster = new DemandForecaster(new FixedSeason(1.5));

        var pickup = forecaster.Forecast(target, history, ForecastMethods.Pickup, Today);
        var seasonal = forecaster.Forecast(target, history, ForecastMethods.Seasonal, Today);

        Assert.Equal(10, pickup.Predicted); // 4 + 6
        Assert.Equal(13, seasonal.Predicted); // 4 + 6 × 1.5
        Assert.Equal(ForecastBasis.Tour, seasonal.Basis);
        Assert.Equal(ForecastRisk.Low, pickup.Risk);
    }

    /// <summary>ML.NET's SSA needs Intel MKL, which has no Apple Silicon build: skipped there, managed SSA runs.
    /// </summary>
    private sealed class MklFactAttribute : FactAttribute
    {
        public MklFactAttribute()
        {
            if (!MlNetSsaForecaster.IsSupported) Skip = "Intel MKL không có bản cho máy này (ví dụ Mac Apple Silicon).";
        }
    }

    /// <summary>A season that is always <paramref name="ratio"/> times the mean.</summary>
    private sealed class FixedSeason(double ratio) : ISeasonalForecaster
    {
        public IReadOnlyList<double> Forecast(IReadOnlyList<double> series, int horizon) =>
            Enumerable.Repeat(series.Average() * ratio, horizon).ToList();
    }
}
