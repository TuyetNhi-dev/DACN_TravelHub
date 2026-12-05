using TravelHub.Api.Features.Flights;
using TravelHub.Api.Features.Hotels;
using TravelHub.Api.Features.Tours;

namespace TravelHub.Api.Features.Recommendations;

/// <summary>
/// GET /api/tours/{id}/suggestions (ROADMAP 9.3): rule-based, no AI. Hotels and flights are for customers living
/// elsewhere: they reach the tour's departure city, which the tour itself does not cover (see
/// docs/architecture/suggestions-9.3.md). Any group may be empty.
/// </summary>
public sealed record TourRecommendationsDto(
    IReadOnlyList<RecommendedTourDto> Tours,
    IReadOnlyList<RecommendedHotelDto> Hotels,
    IReadOnlyList<RecommendedFlightDto> Flights);

/// <summary>Reasons are Vietnamese sentences, strongest first.</summary>
public sealed record RecommendedTourDto(TourSummaryDto Tour, IReadOnlyList<string> Reasons);

public sealed record RecommendedHotelDto(HotelSummaryDto Hotel, IReadOnlyList<string> Reasons);

public sealed record RecommendedFlightDto(FlightOfferDto Offer, IReadOnlyList<string> Reasons);

/// <summary>A bookable departure: open, after today, seats left (same rule as TourService.IsBookable).</summary>
public sealed record BookableDeparture(DateOnly Date, ulong CityId, string City);

/// <summary>What the rules compare between two published tours. Departures are soonest first.</summary>
public sealed record TourProfile(
    ulong Id,
    ulong DestinationId,
    string Destination,
    ulong? CategoryId,
    string? Category,
    int DurationDays,
    IReadOnlyList<string> Collections,
    IReadOnlyList<BookableDeparture> Departures);

public sealed record ScoredTour(ulong TourId, int Score, IReadOnlyList<string> Reasons);
