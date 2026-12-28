namespace TravelHub.Api.Features.RevenueManagement;

/// <summary>
/// EMSR-b (Belobaba, 1989; Talluri &amp; van Ryzin, 2004, §2.2.4.2): for each class j+1, classes 1..j are
/// pooled into one with demand N(Σμ, √Σσ²) and the demand-weighted mean fare, and Littlewood's rule gives the
/// seats protected for them against class j+1.
/// </summary>
public static class EmsrB
{
    public static ProtectionPlan Optimize(IReadOnlyList<FareClass> classes, int capacity)
    {
        var continuous = ContinuousLevels(classes, capacity);
        var levels = new int[continuous.Length];
        for (var j = 0; j < levels.Length; j++)
            // Nesting: the seats kept for classes 1..j+1 can never be fewer than those kept for 1..j.
            levels[j] = Math.Max(j == 0 ? 0 : levels[j - 1], Littlewood.Round(continuous[j], capacity));
        return new ProtectionPlan(capacity, levels);
    }

    /// <summary>The real-valued nested protection levels y_1..y_{n−1}, before rounding.</summary>
    public static double[] ContinuousLevels(IReadOnlyList<FareClass> classes, int capacity)
    {
        FareClassGuard.Validate(classes, capacity);
        var levels = new double[classes.Count - 1];
        double mean = 0, variance = 0, revenue = 0, prices = 0;
        for (var j = 0; j < levels.Length; j++)
        {
            var c = classes[j];
            mean += c.MeanDemand;
            variance += c.DemandStdDev * c.DemandStdDev;
            revenue += (double)c.Price * c.MeanDemand;
            prices += (double)c.Price;
            // With no expected demand there is nothing to weight by; the plain mean fare keeps the rule defined.
            var pooledPrice = mean > 0 ? revenue / mean : prices / (j + 1);
            levels[j] = Littlewood.Continuous(mean, Math.Sqrt(variance), (double)classes[j + 1].Price / pooledPrice,
                capacity);
        }
        return levels;
    }
}
