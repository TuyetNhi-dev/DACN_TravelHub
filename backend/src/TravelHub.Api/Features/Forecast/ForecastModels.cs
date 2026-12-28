namespace TravelHub.Api.Features.Forecast;

/// <summary>Paid guests (adults + children) booked by <see cref="DaysBefore"/> days before the departure.</summary>
public sealed record CurvePoint(int DaysBefore, int CumulativePaid);

/// <summary>The booking curve of one past departure: real (from payments) or simulated (migration 031).</summary>
public sealed record DepartureCurve(ulong TourId, string Region, int DurationDays, DateOnly DepartureDate,
    int Capacity, int MinGuests, IReadOnlyList<CurvePoint> Points, bool IsSimulated)
{
    /// <summary>A step curve: the latest observation made no later than <paramref name="daysBefore"/> days before
    /// (the point with the smallest DaysBefore still ≥ the day asked); nothing booked before the first point.</summary>
    public int PaidAt(int daysBefore) =>
        Points.Where(p => p.DaysBefore >= daysBefore).OrderBy(p => p.DaysBefore).FirstOrDefault()?.CumulativePaid ?? 0;

    public int Final => PaidAt(0);
}

/// <summary>A departure still on sale, as seen today.</summary>
public sealed record ForecastTarget(ulong DepartureId, ulong TourId, string Region, int DurationDays,
    DateOnly DepartureDate, int Capacity, int MinGuests, int PaidNow);

/// <param name="Predicted">Paid guests expected on the day of departure (at most the capacity); null = not enough
/// history.</param>
/// <param name="Basis">Which past departures the forecast learned from (<see cref="ForecastBasis"/>).</param>
/// <param name="Demand">The same model without the capacity cap (unconstrained demand, for revenue management):
/// guests who would book if seats were unlimited; at least what is paid.</param>
public sealed record ForecastResult(string Method, double? Predicted, int? Low, int? High, string? Risk,
    double? RiskProbability, int PaidNow, int DaysBefore, string? Basis, double? Demand = null, int? DemandLow = null,
    int? DemandHigh = null);

public static class ForecastMethods
{
    public const string Naive = "naive";
    public const string Pickup = "pickup";
    public const string Seasonal = "seasonal";

    public static readonly IReadOnlyList<string> All = [Naive, Pickup, Seasonal];
}

public static class ForecastBasis
{
    public const string Tour = "tour";
    public const string RegionDuration = "region_duration";
    public const string All = "all";
}

public static class ForecastRisk
{
    public const string High = "high";
    public const string Medium = "medium";
    public const string Low = "low";
}
