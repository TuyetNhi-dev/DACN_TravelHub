namespace TravelHub.Api.Features.RevenueManagement;

/// <summary>One fare class of one departure (departure_fare_classes), dearest first by <see cref="Rank"/>.</summary>
/// <param name="SalesUntilDays">On sale while days before departure ≥ this; null = until the sales cut-off.</param>
/// <param name="ProtectionLevel">Seats kept for the dearer classes: this class sells only above them.</param>
public sealed record DepartureFareClass(string Code, int Rank, decimal PriceRatio, int? SalesUntilDays,
    int ProtectionLevel, double? ForecastDemand = null, DateTime? ComputedAt = null);

/// <summary>A departure's fares in one class; a null child fare still means "children pay the adult fare".</summary>
public sealed record ClassFares(decimal Adult, decimal? Child, decimal? Infant);

public enum FareClassState { OnSale, AtLimit, SalesEnded }

/// <summary>
/// Selling by class with standard nesting: n guests buy class j when j is still before its last purchase day and
/// (seats left − n) ≥ the seats protected for the dearer classes. The cheapest such class wins; the dearest class
/// protects nothing and has no purchase deadline, so it always fits when the seats do.
/// </summary>
public static class FareClassRules
{
    /// <summary>Class prices are rounded to the nearest 1.000 đ, halves up (decided for Lượt B).</summary>
    public const decimal PriceStep = 1_000m;

    public static bool IsBeforeDeadline(DepartureFareClass fareClass, DateOnly departureDate, DateOnly today) =>
        fareClass.SalesUntilDays is not { } days || departureDate.DayNumber - today.DayNumber >= days;

    /// <summary>The last day this class can be bought; null when it sells until the departure's cut-off.</summary>
    public static DateOnly? LastPurchaseDate(DepartureFareClass fareClass, DateOnly departureDate) =>
        fareClass.SalesUntilDays is { } days ? departureDate.AddDays(-days) : null;

    /// <summary>The cheapest class open for <paramref name="seats"/> guests; null when none fits (or there are no
    /// classes at all, when the departure sells at its single price).</summary>
    public static DepartureFareClass? Choose(IReadOnlyList<DepartureFareClass> classes, int seatsLeft, int seats,
        DateOnly departureDate, DateOnly today) =>
        classes.OrderByDescending(c => c.Rank).FirstOrDefault(c => IsBeforeDeadline(c, departureDate, today)
            && seatsLeft - seats >= c.ProtectionLevel);

    /// <summary>Guests this class can still take at once (0 when closed by date or by its limit).</summary>
    public static int SeatsAvailable(DepartureFareClass fareClass, int seatsLeft, DateOnly departureDate,
        DateOnly today) =>
        IsBeforeDeadline(fareClass, departureDate, today) ? Math.Max(0, seatsLeft - fareClass.ProtectionLevel) : 0;

    public static FareClassState State(DepartureFareClass fareClass, int seatsLeft, DateOnly departureDate,
        DateOnly today) =>
        !IsBeforeDeadline(fareClass, departureDate, today) ? FareClassState.SalesEnded
            : seatsLeft > fareClass.ProtectionLevel ? FareClassState.OnSale : FareClassState.AtLimit;

    /// <summary>True when some class is closed by its limit (not by its date): the departure keeps seats for the
    /// dearer fares.</summary>
    public static bool IsProtecting(IReadOnlyList<DepartureFareClass> classes, int seatsLeft, DateOnly departureDate,
        DateOnly today) =>
        seatsLeft > 0 && classes.Any(c => State(c, seatsLeft, departureDate, today) == FareClassState.AtLimit);

    public static decimal Price(decimal fare, decimal ratio) => ratio == 1
        ? fare
        : Math.Round(fare * ratio / PriceStep, MidpointRounding.AwayFromZero) * PriceStep;

    public static ClassFares Fares(decimal adult, decimal? child, decimal? infant, decimal ratio) =>
        new(Price(adult, ratio), child is { } c ? Price(c, ratio) : null, infant);
}
