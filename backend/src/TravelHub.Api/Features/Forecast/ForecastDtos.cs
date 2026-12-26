namespace TravelHub.Api.Features.Forecast;

/// <summary>The latest forecast of a departure. Predicted is null when there was not enough history.</summary>
/// <param name="TrainedOnSimulated">The model learned from simulated history (the UI says so).</param>
public sealed record DepartureForecastDto(string Method, double? Predicted, int? Low, int? High, string? Risk,
    double? RiskProbability, int PaidNow, int DaysBefore, string? Basis, bool TrainedOnSimulated, DateTime ComputedAt);

/// <summary>The chart of one departure: its real booking curve so far, and the forecast for the day it leaves.
/// </summary>
public sealed record DepartureForecastDetailDto(string DepartureId, string TourCode, string TourTitle,
    DateOnly DepartureDate, int Capacity, int MinGuests, IReadOnlyList<CurvePoint> Actual,
    DepartureForecastDto? Forecast);

public sealed record ForecastRunDto(int Computed, DateTime ComputedAt, string Method);

/// <summary>A latest forecast with what the tool and the briefing need about its departure.</summary>
public sealed record ForecastedDeparture(ulong DepartureId, string TourCode, DateOnly DepartureDate, int MinGuests,
    int Capacity, DepartureForecastDto Forecast);
