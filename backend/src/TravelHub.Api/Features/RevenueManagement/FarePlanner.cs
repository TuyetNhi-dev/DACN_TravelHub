namespace TravelHub.Api.Features.RevenueManagement;

/// <summary>The latest unconstrained demand forecast of a departure (no capacity cap) and its 10%–90% band.</summary>
public sealed record DemandOutlook(double Predicted, int Low, int High);

/// <summary>A class's new protection level and the demand still expected for it.</summary>
public sealed record ClassPlan(string Code, int ProtectionLevel, double? ForecastDemand);

/// <summary>
/// The nightly plan of one departure (policy 5 of the experiment, re-optimised EMSR-b): each class's forecast is
/// the departure forecast × its demand share, less the seats it has already sold (held or paid); classes past their
/// last purchase day drop out; EMSR-b on what is left gives the nested protection levels within the seats left.
/// </summary>
public static class FarePlanner
{
    /// <summary>z of the 90th percentile: the forecast's 10%–90% band spans 2·1.2816·σ for normal errors.</summary>
    public const double BandZ = 1.281552;

    /// <summary>Plans for the classes still before their deadline only; the others keep their last result.
    /// Without a forecast nothing is protected (decided for Lượt B).</summary>
    public static IReadOnlyList<ClassPlan> Plan(IReadOnlyList<DepartureFareClass> classes, DemandOutlook? outlook,
        IReadOnlyDictionary<string, int> sold, int seatsLeft, DateOnly departureDate, DateOnly today,
        Func<string, double> shareOf)
    {
        var open = classes.Where(c => FareClassRules.IsBeforeDeadline(c, departureDate, today))
            .OrderBy(c => c.Rank).ToList();
        if (open.Count == 0) return [];
        if (outlook is null) return open.Select(c => new ClassPlan(c.Code, 0, null)).ToList();
        var spread = Math.Max(0, outlook.High - outlook.Low) / (2 * BandZ);
        var remaining = open.Select(c => Remaining(c, outlook.Predicted, spread, shareOf(c.Code),
            sold.GetValueOrDefault(c.Code))).ToList();
        var plan = EmsrB.Optimize(remaining, Math.Max(0, seatsLeft));
        return open.Select((c, k) => new ClassPlan(c.Code, k == 0 ? 0 : plan.ProtectionLevels[k - 1],
            Math.Round(remaining[k].MeanDemand, 2))).ToList();
    }

    /// <summary>μ' = max(0, μ·s − sold), σ' = σ·√s·√(μ'/(μ·s)): the spread shrinks with the demand left, as in the
    /// experiment. The price is the ratio itself: EMSR-b only compares fares with each other.</summary>
    private static FareClass Remaining(DepartureFareClass c, double predicted, double spread, double share, int sold)
    {
        var forecast = Math.Max(0, predicted * share);
        var mean = Math.Max(0, forecast - sold);
        var sd = forecast > 0 ? spread * Math.Sqrt(share) * Math.Sqrt(mean / forecast) : 0;
        return new FareClass(c.Code, c.PriceRatio, mean, sd);
    }
}
