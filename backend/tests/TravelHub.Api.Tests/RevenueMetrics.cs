namespace TravelHub.Api.Tests;

/// <summary>A mean and the half-width of its 95% confidence interval (normal approximation, 1.96·s/√n).</summary>
public readonly record struct Estimate(double Mean, double HalfWidth)
{
    public const double Z95 = 1.959964;

    public static Estimate Of(IReadOnlyList<double> values)
    {
        var mean = values.Average();
        var variance = values.Sum(v => (v - mean) * (v - mean)) / (values.Count - 1);
        return new(mean, Z95 * Math.Sqrt(variance / values.Count));
    }

    /// <summary>The paired difference as a percentage of a baseline mean. The baseline is treated as fixed: with
    /// 10 000 iterations its own error is small next to the difference's.</summary>
    public static Estimate PercentOf(IReadOnlyList<double> values, IReadOnlyList<double> baseline)
    {
        var mean = baseline.Average();
        if (mean == 0) return new(double.NaN, double.NaN);
        var diff = Of(values.Select((v, i) => v - baseline[i]).ToArray());
        return new(100 * diff.Mean / mean, 100 * diff.HalfWidth / mean);
    }
}

/// <summary>One CSV row: one policy on one scenario.</summary>
public sealed record PolicyMetrics(RevenueScenario Scenario, PolicyRuns Runs, Estimate Revenue, Estimate UpliftVsFcfs,
    Estimate ShareOfHindsight, Estimate LoadFactor, Estimate HighSpill)
{
    public static IReadOnlyList<PolicyMetrics> For(RevenueScenario scenario, IReadOnlyList<PolicyRuns> runs)
    {
        var fcfs = runs.Single(r => r.Policy == RevenuePolicy.Fcfs).Revenue;
        var hindsight = runs.Single(r => r.Policy == RevenuePolicy.Hindsight).Revenue;
        return runs.Select(r =>
        {
            var share = Estimate.PercentOf(r.Revenue, hindsight);
            return new PolicyMetrics(scenario, r, Estimate.Of(r.Revenue), Estimate.PercentOf(r.Revenue, fcfs),
                share with { Mean = 100 + share.Mean },
                Estimate.Of(r.Sold.Select(s => scenario.Seats == 0 ? 0 : 100.0 * s / scenario.Seats).ToArray()),
                Estimate.Of(r.HighSpill.Select(s => (double)s).ToArray()));
        }).ToList();
    }
}
