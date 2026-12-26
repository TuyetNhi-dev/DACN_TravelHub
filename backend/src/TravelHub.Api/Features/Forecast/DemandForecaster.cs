namespace TravelHub.Api.Features.Forecast;

/// <summary>
/// One forecast for one departure "as of" a day: learns only from departures that left before that day, so the
/// backtest can stand at any past origin with no look-ahead. Holds a cache of seasonal factors per region and day,
/// so create one per run.
/// </summary>
public sealed class DemandForecaster(ISeasonalForecaster seasons)
{
    private readonly Dictionary<(string Region, DateOnly Today, int Weeks), double> factors = [];

    public ForecastResult Forecast(ForecastTarget target, IReadOnlyList<DepartureCurve> history, string method,
        DateOnly today)
    {
        var daysBefore = Math.Max(0, target.DepartureDate.DayNumber - today.DayNumber);
        var past = history.Where(c => c.DepartureDate < today).ToList();
        var empty = new ForecastResult(method, null, null, null, null, null, target.PaidNow, daysBefore, null);
        if (PickupModel.Reference(past, target.TourId, target.Region, target.DurationDays) is not var (curves, basis))
            return empty;
        var predicted = Predict(method, target, daysBefore, curves, past, today);
        var residuals = Residuals(method, curves, daysBefore);
        if (predicted is not { } value || residuals.Count < ForecastRules.MinSamples) return empty;
        var (low, high) = ForecastRules.Interval(value, residuals, target.PaidNow, target.Capacity);
        var probability = ForecastRules.ShortageProbability(value, residuals, target.MinGuests, target.PaidNow);
        return new ForecastResult(method, value, low, high, ForecastRules.RiskLevel(probability), probability,
            target.PaidNow, daysBefore, basis);
    }

    private double? Predict(string method, ForecastTarget target, int daysBefore, IReadOnlyList<DepartureCurve> curves,
        IReadOnlyList<DepartureCurve> past, DateOnly today) => method switch
    {
        ForecastMethods.Naive => PickupModel.Naive(target.PaidNow, daysBefore, target.Capacity),
        ForecastMethods.Pickup => PickupModel.Additive(target.PaidNow, PickupModel.MeanPickup(curves, daysBefore),
            target.Capacity),
        ForecastMethods.Seasonal => PickupModel.Additive(target.PaidNow,
            PickupModel.MeanPickup(curves, daysBefore) * SeasonFactor(target, past, today), target.Capacity),
        _ => throw new ArgumentOutOfRangeException(nameof(method), method, "Unknown forecast method."),
    };

    /// <summary>Errors of the method on the reference departures at the same day-before, leave-one-out for pickup.
    /// The seasonal method reuses the pickup errors: the season moves the point, not the spread (approximation noted in
    /// forecast-theory.md).</summary>
    private static List<double> Residuals(string method, IReadOnlyList<DepartureCurve> curves, int daysBefore)
    {
        if (method == ForecastMethods.Naive)
            return curves.Select(c => (c, Predicted: PickupModel.Naive(c.PaidAt(daysBefore), daysBefore, c.Capacity)))
                .Where(x => x.Predicted is not null).Select(x => x.c.Final - x.Predicted!.Value).ToList();
        if (curves.Count < 2) return [];
        return curves.Select(c => c.Final - PickupModel.Additive(c.PaidAt(daysBefore),
            PickupModel.MeanPickupWithout(curves, daysBefore, c), c.Capacity)).ToList();
    }

    private double SeasonFactor(ForecastTarget target, IReadOnlyList<DepartureCurve> past, DateOnly today)
    {
        var weeks = Math.Min(SeasonalAdjuster.WeeksAhead(today, target.DepartureDate), SeasonalAdjuster.MaxHorizonWeeks);
        var key = (target.Region, today, weeks);
        if (factors.TryGetValue(key, out var cached)) return cached;
        var region = past.Where(c => c.Region == target.Region).ToList();
        var factor = 1.0;
        if (region.Count >= ForecastRules.MinSamples)
        {
            var series = SeasonalAdjuster.WeeklySeries(region, today, SeasonalAdjuster.SeriesWeeks);
            factor = SeasonalAdjuster.Factor(seasons.Forecast(series, weeks)[weeks - 1], series.Average());
        }
        return factors[key] = factor;
    }
}
