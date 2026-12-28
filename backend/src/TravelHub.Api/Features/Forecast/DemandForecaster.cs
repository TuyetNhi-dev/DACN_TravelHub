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
        var unconstrained = Unconstrained(method, target, daysBefore, curves, past, today);
        var residuals = Residuals(method, curves, daysBefore);
        if (unconstrained is not { } raw || residuals.Count < ForecastRules.MinSamples) return empty;
        // Guests expected = min(demand, seats): the warnings and the chart; revenue management reads the demand.
        var value = ForecastRules.Clamp(raw, target.PaidNow, target.Capacity);
        var demand = Math.Max(raw, target.PaidNow);
        var (low, high) = ForecastRules.Interval(value, residuals, target.PaidNow, target.Capacity);
        var (demandLow, demandHigh) = ForecastRules.DemandInterval(demand, residuals, target.PaidNow);
        var probability = ForecastRules.ShortageProbability(value, residuals, target.MinGuests, target.PaidNow);
        return new ForecastResult(method, value, low, high, ForecastRules.RiskLevel(probability), probability,
            target.PaidNow, daysBefore, basis, demand, demandLow, demandHigh);
    }

    /// <summary>The model's value before the capacity cap (PickupModel.Additive and Naive apply that cap).</summary>
    private double? Unconstrained(string method, ForecastTarget target, int daysBefore,
        IReadOnlyList<DepartureCurve> curves, IReadOnlyList<DepartureCurve> past, DateOnly today) => method switch
    {
        ForecastMethods.Naive => PickupModel.NaiveDemand(target.PaidNow, daysBefore),
        ForecastMethods.Pickup => target.PaidNow + PickupModel.MeanPickup(curves, daysBefore),
        ForecastMethods.Seasonal => target.PaidNow
            + PickupModel.MeanPickup(curves, daysBefore) * SeasonFactor(target, past, today),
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
        return PickupModel.LeaveOneOut(curves, daysBefore).Select(x => x.Curve.Final - x.Predicted).ToList();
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
