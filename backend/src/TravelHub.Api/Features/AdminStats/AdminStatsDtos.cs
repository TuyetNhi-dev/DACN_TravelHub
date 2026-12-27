using TravelHub.Api.Features.Admin.Departures;

namespace TravelHub.Api.Features.AdminStats;

/// <summary>GET /api/admin/stats query. Dates are Vietnamese calendar days, both included.</summary>
public sealed record AdminStatsQuery(DateOnly? From, DateOnly? To, string? ServiceType, string? Scope);

/// <summary>A headline figure and the same figure over the previous period of equal length.</summary>
/// <param name="ChangePercent">Null without a base to compare (previous zero or unknown).</param>
public sealed record StatFigureDto(decimal? Value, decimal? Previous, decimal? ChangePercent);

/// <param name="Revenue">Collected minus refunded in the period; may be negative.</param>
/// <param name="CancelRate">Cancelled orders among the orders created in the period, in percent.</param>
public sealed record StatsCardsDto(StatFigureDto Revenue, StatFigureDto Orders, StatFigureDto Confirmed,
    StatFigureDto CancelRate, StatFigureDto AverageOrder);

/// <summary>One point of the revenue line: <c>Bucket</c> is "yyyy-MM-dd" (by day) or "yyyy-MM" (by month).</summary>
public sealed record RevenuePointDto(string Bucket, decimal Collected, decimal Refunded, decimal Revenue);

public sealed record CountByKeyDto(string Key, int Count);

public sealed record AmountByKeyDto(string Key, decimal Amount);

/// <summary>No customer data: the tour and what it earned.</summary>
public sealed record TopTourDto(string TourId, string TourCode, string TourTitle, decimal Revenue, int Guests);

public sealed record LowFillDepartureDto(string DepartureId, string TourId, string TourCode, string TourTitle,
    DateOnly DepartureDate, string? BranchName, int ReservedSeats, int Capacity, decimal FillPercent);

public sealed record RefundQueueTotalsDto(int Count, decimal Amount);

public sealed record AdminStatsDto(DateOnly From, DateOnly To, DateOnly PreviousFrom, DateOnly PreviousTo,
    string GroupBy, string? ServiceType, StatsCardsDto Cards, IReadOnlyList<RevenuePointDto> Revenue,
    IReadOnlyList<CountByKeyDto> OrdersByStatus, IReadOnlyList<AmountByKeyDto> PaymentsByProvider,
    IReadOnlyList<TopTourDto> TopTours, IReadOnlyList<LowFillDepartureDto> LowFillDepartures,
    RefundQueueTotalsDto RefundQueue, IReadOnlyList<UnderMinimumDepartureDto> UnderMinimum,
    OutstandingTotalsDto? Outstanding = null);

/// <summary>"Còn phải thu": what confirmed deposit orders of the scope still owe, now (not limited to the period).
/// Revenue stays collected minus refunded, so a deposit counts when paid and the balance when paid.</summary>
public sealed record OutstandingTotalsDto(int Orders, decimal Amount);

/// <summary>Order counts of one period, read in one query.</summary>
public sealed record OrderTotals(int Orders, int Confirmed, int Cancelled, int PaidOrders, decimal PaidTotal);
