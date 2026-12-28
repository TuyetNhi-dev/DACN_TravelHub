namespace TravelHub.Api.Features.RevenueManagement;

/// <summary>One fare class of a departure and its remaining demand, D ~ Normal(<see cref="MeanDemand"/>,
/// <see cref="DemandStdDev"/>). Lists of classes are ordered from the dearest fare to the cheapest.</summary>
public sealed record FareClass(string Name, decimal Price, double MeanDemand, double DemandStdDev);

internal static class FareClassGuard
{
    public static void Validate(IReadOnlyList<FareClass> classes, int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(capacity);
        if (classes.Count == 0) throw new ArgumentException("At least one fare class is needed.", nameof(classes));
        for (var i = 0; i < classes.Count; i++)
        {
            var c = classes[i];
            if (c.Price <= 0) throw new ArgumentException($"Fare class {i} has no positive price.", nameof(classes));
            if (!double.IsFinite(c.MeanDemand) || c.MeanDemand < 0 || !double.IsFinite(c.DemandStdDev)
                || c.DemandStdDev < 0)
                throw new ArgumentException($"Fare class {i} has an invalid demand.", nameof(classes));
            if (i > 0 && c.Price > classes[i - 1].Price)
                throw new ArgumentException("Fare classes must go from the dearest to the cheapest.", nameof(classes));
        }
    }
}
