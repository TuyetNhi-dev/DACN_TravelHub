namespace TravelHub.Api.Features.Forecast;

/// <summary>
/// Naive scaling and additive pickup (Weatherford &amp; Kimes, 2003): final = paid now + the mean pickup that past
/// departures of the same tour gained from the same number of days before to the day they left.
/// </summary>
public static class PickupModel
{
    /// <summary>Paid now × selling days in total / selling days so far, at most the capacity; null when no selling
    /// day has passed yet.</summary>
    public static double? Naive(int paidNow, int daysBefore, int capacity) =>
        NaiveDemand(paidNow, daysBefore) is { } demand ? Math.Min(capacity, demand) : null;

    /// <summary>The naive scaling without the capacity cap.</summary>
    public static double? NaiveDemand(int paidNow, int daysBefore)
    {
        var sold = ForecastRules.SalesWindowDays - daysBefore;
        if (sold <= 0) return null;
        return paidNow * (double)ForecastRules.SalesWindowDays / sold;
    }

    public static double MeanPickup(IReadOnlyList<DepartureCurve> reference, int daysBefore) =>
        reference.Average(c => c.Final - c.PaidAt(daysBefore));

    /// <summary>The mean pickup without one curve, to measure the error on that curve honestly (leave-one-out).
    /// </summary>
    public static double MeanPickupWithout(IReadOnlyList<DepartureCurve> reference, int daysBefore,
        DepartureCurve left)
    {
        var total = reference.Sum(c => c.Final - c.PaidAt(daysBefore));
        return (total - (left.Final - left.PaidAt(daysBefore))) / (double)(reference.Count - 1);
    }

    /// <summary>Each curve's final as the pickup method would have predicted it from the others (leave-one-out),
    /// from one total so it stays O(n).</summary>
    public static IEnumerable<(DepartureCurve Curve, double Predicted)> LeaveOneOut(IReadOnlyList<DepartureCurve> curves,
        int daysBefore)
    {
        var total = curves.Sum(c => c.Final - c.PaidAt(daysBefore));
        return curves.Select(c => (c, Additive(c.PaidAt(daysBefore),
            (total - (c.Final - c.PaidAt(daysBefore))) / (double)(curves.Count - 1), c.Capacity)));
    }

    public static double Additive(int paidNow, double pickup, int capacity) =>
        ForecastRules.Clamp(paidNow + pickup, paidNow, capacity);

    /// <summary>Past departures to learn from: the same tour; too few → same region and duration; too few → all.
    /// Null when even all of them are fewer than <see cref="ForecastRules.MinSamples"/>.</summary>
    public static (IReadOnlyList<DepartureCurve> Curves, string Basis)? Reference(IReadOnlyList<DepartureCurve> history,
        ulong tourId, string region, int durationDays)
    {
        var tour = history.Where(c => c.TourId == tourId).ToList();
        if (tour.Count >= ForecastRules.MinSamples) return (tour, ForecastBasis.Tour);
        var similar = history.Where(c => c.Region == region && c.DurationDays == durationDays).ToList();
        if (similar.Count >= ForecastRules.MinSamples) return (similar, ForecastBasis.RegionDuration);
        return history.Count >= ForecastRules.MinSamples ? (history, ForecastBasis.All) : null;
    }
}
