namespace TravelHub.Api.Features.Forecast;

/// <summary>Interval and shortage risk from past errors (empirical residual quantiles); see forecast-theory.md.
/// </summary>
public static class ForecastRules
{
    /// <summary>Days a departure is on sale before it leaves, for the naive method (bookings rarely start earlier).
    /// </summary>
    public const int SalesWindowDays = 90;
    /// <summary>Fewer past departures than this in every fallback group: no forecast, never a guess.</summary>
    public const int MinSamples = 8;
    public const double LowQuantile = 0.1;
    public const double HighQuantile = 0.9;
    public const double HighRiskFrom = 0.5;
    public const double MediumRiskFrom = 0.2;

    /// <summary>Linear interpolation between order statistics (Hyndman–Fan type 7, the R and NumPy default).</summary>
    public static double Quantile(IReadOnlyList<double> values, double q)
    {
        var sorted = values.Order().ToArray();
        var h = (sorted.Length - 1) * q;
        var below = (int)Math.Floor(h);
        return below + 1 >= sorted.Length ? sorted[^1] : sorted[below] + (h - below) * (sorted[below + 1] - sorted[below]);
    }

    /// <summary>The 10%–90% band: predicted + residual quantiles, never under what is already paid nor over capacity.
    /// </summary>
    public static (int Low, int High) Interval(double predicted, IReadOnlyList<double> residuals, int paidNow,
        int capacity)
    {
        var low = (int)Math.Round(predicted + Quantile(residuals, LowQuantile), MidpointRounding.AwayFromZero);
        var high = (int)Math.Round(predicted + Quantile(residuals, HighQuantile), MidpointRounding.AwayFromZero);
        return (Math.Clamp(low, paidNow, capacity), Math.Clamp(high, paidNow, capacity));
    }

    /// <summary>The same band for the unconstrained demand: never under what is paid, no capacity cap.</summary>
    public static (int Low, int High) DemandInterval(double demand, IReadOnlyList<double> residuals, int paidNow)
    {
        var low = (int)Math.Round(demand + Quantile(residuals, LowQuantile), MidpointRounding.AwayFromZero);
        var high = (int)Math.Round(demand + Quantile(residuals, HighQuantile), MidpointRounding.AwayFromZero);
        return (Math.Max(low, paidNow), Math.Max(high, paidNow));
    }

    /// <summary>P(final &lt; min_guests): the share of past errors that would land under the minimum. Zero once the
    /// minimum is already paid.</summary>
    public static double ShortageProbability(double predicted, IReadOnlyList<double> residuals, int minGuests,
        int paidNow) =>
        paidNow >= minGuests || residuals.Count == 0 ? 0
            : residuals.Count(r => predicted + r < minGuests) / (double)residuals.Count;

    public static string RiskLevel(double probability) => probability >= HighRiskFrom ? ForecastRisk.High
        : probability >= MediumRiskFrom ? ForecastRisk.Medium : ForecastRisk.Low;

    public static double Clamp(double value, int paidNow, int capacity) => Math.Clamp(value, paidNow, capacity);
}
