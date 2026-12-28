namespace TravelHub.Api.Features.RevenueManagement;

/// <summary>
/// Littlewood's rule (1972) for two fares: keep y* seats for the dearer fare where P(D_high &gt; y*) = p_low / p_high,
/// so y* = μ + σ·Φ⁻¹(1 − p_low / p_high) for normal demand.
/// </summary>
public static class Littlewood
{
    public static int ProtectionLevel(FareClass high, decimal lowPrice, int capacity)
    {
        FareClassGuard.Validate([high], capacity);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(lowPrice);
        return Round(Continuous(high.MeanDemand, high.DemandStdDev, (double)(lowPrice / high.Price), capacity),
            capacity);
    }

    /// <summary>The real-valued y*. A lower fare worth as much as the higher one protects nothing; with no spread the
    /// demand is known and protected exactly.</summary>
    public static double Continuous(double mean, double stdDev, double priceRatio, int capacity)
    {
        if (priceRatio >= 1) return 0;
        if (priceRatio <= 0) return capacity;
        if (stdDev == 0) return mean;
        return mean + stdDev * NormalDistribution.InverseCdf(1 - priceRatio);
    }

    /// <summary>Nearest seat, halves up, kept in [0, capacity]. Demand comes in whole guests: seat y is worth
    /// protecting when p_high·P(D ≥ y) ≥ p_low, and with the continuity correction P(D ≥ y) ≈ P(X &gt; y − 0.5),
    /// which holds for every y up to the nearest integer of the continuous y*.</summary>
    public static int Round(double level, int capacity) =>
        (int)Math.Round(Math.Clamp(level, 0, capacity), MidpointRounding.AwayFromZero);
}
