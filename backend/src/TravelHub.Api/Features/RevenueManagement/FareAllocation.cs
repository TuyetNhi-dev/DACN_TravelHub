namespace TravelHub.Api.Features.RevenueManagement;

/// <param name="State">on_sale | at_limit (closed by its limit) | sales_ended (past its last purchase day).</param>
public sealed record FareAllocationRowDto(string Code, string Name, decimal AdultPrice, DateOnly? LastPurchaseDate,
    double? ForecastDemand, int ProtectionLevel, int Sold, string State);

/// <summary>"Phân bổ chỗ theo hạng giá" of one departure.</summary>
/// <param name="Enabled">False: seats are sold at the standard fare and these numbers are a suggestion only.</param>
public sealed record FareAllocationDto(string DepartureId, bool Enabled, DateTime? ComputedAt, int SeatsLeft,
    IReadOnlyList<FareAllocationRowDto> Classes);

public static class FareAllocationStates
{
    public const string OnSale = "on_sale";
    public const string AtLimit = "at_limit";
    public const string SalesEnded = "sales_ended";

    public static string Of(FareClassState state) => state switch
    {
        FareClassState.AtLimit => AtLimit,
        FareClassState.SalesEnded => SalesEnded,
        _ => OnSale,
    };
}

public static class FareAllocation
{
    public static FareAllocationDto Build(string departureId, IReadOnlyList<DepartureFareClass> classes,
        IReadOnlyDictionary<string, int> sold, decimal adultPrice, int seatsLeft, DateOnly departureDate,
        DateOnly today, RevenueManagementOptions settings) =>
        new(departureId, settings.FareClassesEnabled, classes.Max(c => c.ComputedAt), seatsLeft,
            classes.OrderBy(c => c.Rank).Select(c => new FareAllocationRowDto(c.Code, settings.NameOf(c.Code),
                FareClassRules.Price(adultPrice, c.PriceRatio), FareClassRules.LastPurchaseDate(c, departureDate),
                c.ForecastDemand, c.ProtectionLevel, sold.GetValueOrDefault(c.Code),
                FareAllocationStates.Of(FareClassRules.State(c, seatsLeft, departureDate, today)))).ToList());
}
