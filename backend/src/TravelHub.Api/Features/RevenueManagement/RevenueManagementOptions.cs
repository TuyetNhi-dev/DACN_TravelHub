namespace TravelHub.Api.Features.RevenueManagement;

/// <summary>RevenueManagement:* settings: the fare classes of every departure, dearest first.</summary>
public sealed class RevenueManagementOptions
{
    public const string Section = "RevenueManagement";

    /// <summary>The demand shares are an ASSUMPTION: past bookings carry no fare class to estimate them from
    /// (docs/research/revenue-management.md).</summary>
    public FareClassOption[] FareClasses { get; set; } =
    [
        new() { Name = "Tiêu chuẩn", PriceRatio = 1.00, DemandShare = 0.30 },
        new() { Name = "Ưu đãi", PriceRatio = 0.85, DemandShare = 0.40 },
        new() { Name = "Siêu tiết kiệm", PriceRatio = 0.70, DemandShare = 0.30 },
    ];

    /// <summary>Splits the forecast of one departure over the classes. Class demands are taken as independent with
    /// variance proportional to their share (σ_i = σ·√s_i), so the total keeps the forecast's σ.</summary>
    public IReadOnlyList<FareClass> Split(decimal tourPrice, double meanDemand, double demandStdDev)
    {
        var shares = FareClasses.Sum(c => c.DemandShare);
        if (shares <= 0) throw new InvalidOperationException("RevenueManagement:FareClasses has no demand share.");
        return FareClasses.Select(c => new FareClass(c.Name, Math.Round(tourPrice * (decimal)c.PriceRatio),
            meanDemand * c.DemandShare / shares, demandStdDev * Math.Sqrt(c.DemandShare / shares))).ToList();
    }
}

public sealed class FareClassOption
{
    public string Name { get; set; } = "";
    public double PriceRatio { get; set; }
    public double DemandShare { get; set; }
}
