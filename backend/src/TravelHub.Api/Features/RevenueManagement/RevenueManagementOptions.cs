namespace TravelHub.Api.Features.RevenueManagement;

/// <summary>RevenueManagement:* settings: the fare classes of every departure, dearest first.</summary>
public sealed class RevenueManagementOptions
{
    public const string Section = "RevenueManagement";

    /// <summary>False (default): every order is sold at the standard fare and the nightly plan is only a
    /// suggestion for admins. True: seats are sold by class (docs/research/revenue-management.md).</summary>
    public bool FareClassesEnabled { get; set; }

    /// <summary>The classes as configured; empty = <see cref="Defaults"/>. Left empty here because the binder appends
    /// configured array items to a non-empty default instead of replacing it.</summary>
    public FareClassOption[] FareClasses { get; set; } = [];

    private readonly FareClassOption[] defaults = Defaults();

    /// <summary>The classes in force. The demand shares are an ASSUMPTION: past bookings carry no fare class to
    /// estimate them from (docs/research/revenue-management.md).</summary>
    public IReadOnlyList<FareClassOption> Classes => FareClasses.Length > 0 ? FareClasses : defaults;

    public static FareClassOption[] Defaults() =>
    [
        new() { Code = FareClassCodes.Standard, Name = "Tiêu chuẩn", PriceRatio = 1.00, DemandShare = 0.30 },
        new() { Code = "saver", Name = "Ưu đãi", PriceRatio = 0.85, DemandShare = 0.40, SalesUntilDays = 14 },
        new() { Code = "super_saver", Name = "Siêu tiết kiệm", PriceRatio = 0.70, DemandShare = 0.30,
            SalesUntilDays = 30 },
    ];

    /// <summary>The display name of a class code; the code itself when the settings no longer list it.</summary>
    public string NameOf(string code) => Classes.FirstOrDefault(c => c.Code == code)?.Name ?? code;

    public double ShareOf(string code)
    {
        var shares = Classes.Sum(c => c.DemandShare);
        var share = Classes.FirstOrDefault(c => c.Code == code)?.DemandShare ?? 0;
        return shares > 0 ? share / shares : 0;
    }

    /// <summary>Splits the forecast of one departure over the classes. Class demands are taken as independent with
    /// variance proportional to their share (σ_i = σ·√s_i), so the total keeps the forecast's σ.</summary>
    public IReadOnlyList<FareClass> Split(decimal tourPrice, double meanDemand, double demandStdDev)
    {
        var shares = Classes.Sum(c => c.DemandShare);
        if (shares <= 0) throw new InvalidOperationException("RevenueManagement:FareClasses has no demand share.");
        return Classes.Select(c => new FareClass(c.Name, Math.Round(tourPrice * (decimal)c.PriceRatio),
            meanDemand * c.DemandShare / shares, demandStdDev * Math.Sqrt(c.DemandShare / shares))).ToList();
    }
}

public sealed class FareClassOption
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public double PriceRatio { get; set; }
    public double DemandShare { get; set; }
    /// <summary>Last purchase day = departure − this many days; null = until the departure's sales cut-off.</summary>
    public int? SalesUntilDays { get; set; }
}

public static class FareClassCodes
{
    /// <summary>The single price of a departure without classes, and of every order before migration 033.</summary>
    public const string Standard = "standard";
}
