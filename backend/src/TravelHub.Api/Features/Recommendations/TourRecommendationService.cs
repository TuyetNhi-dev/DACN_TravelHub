using TravelHub.Api.Common.Errors;
using TravelHub.Api.Common.Http;
using TravelHub.Api.Common.Time;
using TravelHub.Api.Features.Flights;
using TravelHub.Api.Features.Hotels;
using TravelHub.Api.Features.Tours;

namespace TravelHub.Api.Features.Recommendations;

public sealed class TourRecommendationService(
    TourRecommendationRepository profiles,
    TourRepository tours,
    HotelRepository hotels,
    FlightRepository flights,
    VietnamClock clock)
{
    public async Task<TourRecommendationsDto> GetAsync(string rawId, CancellationToken ct)
    {
        var (anchor, catalogue, today) = await AnchorAsync(rawId, ct);
        var similar = await SimilarToursAsync(anchor, catalogue, today, ct);
        // Hotels and flights lead up to the next departure; a tour with none has nothing to plan around.
        if (anchor.Departures.Count == 0) return new TourRecommendationsDto(similar, [], []);
        var next = anchor.Departures[0];
        return new TourRecommendationsDto(similar, await HotelsAsync(next, ct), await FlightsAsync(next, ct));
    }

    /// <summary>Only the similar tours, without the hotel and flight lookups (the assistant's similar_tours).</summary>
    public async Task<IReadOnlyList<RecommendedTourDto>> SimilarAsync(string rawId, CancellationToken ct)
    {
        var (anchor, catalogue, today) = await AnchorAsync(rawId, ct);
        return await SimilarToursAsync(anchor, catalogue, today, ct);
    }

    private async Task<(TourProfile Anchor, IReadOnlyList<TourProfile> Catalogue, DateOnly Today)> AnchorAsync(
        string rawId, CancellationToken ct)
    {
        var id = ResourceId.Parse(rawId, "id");
        var today = clock.Today;
        var catalogue = await profiles.ListProfilesAsync(today, ct);
        var anchor = catalogue.FirstOrDefault(p => p.Id == id)
            ?? throw ApiException.NotFound("Tour không tồn tại hoặc đã ngừng mở bán.");
        return (anchor, catalogue, today);
    }

    private async Task<IReadOnlyList<RecommendedTourDto>> SimilarToursAsync(TourProfile anchor,
        IReadOnlyList<TourProfile> catalogue, DateOnly today, CancellationToken ct)
    {
        var ranked = TourRecommendationRules.RankTours(anchor, catalogue);
        var summaries = (await tours.ListPublishedByIdsAsync(ranked.Select(r => r.TourId).ToList(), today, ct))
            .ToDictionary(s => s.Id);
        return ranked
            .Where(r => summaries.ContainsKey(r.TourId.ToString()))
            .Select(r => new RecommendedTourDto(summaries[r.TourId.ToString()], r.Reasons))
            .ToList();
    }

    private async Task<IReadOnlyList<RecommendedHotelDto>> HotelsAsync(BookableDeparture next, CancellationToken ct)
    {
        var night = TourRecommendationRules.HotelNight(next);
        var window = new HotelStayWindow(night, night, 1, 1);
        var rows = await hotels.ListPricedInCityAsync(next.CityId, window, TourRecommendationRules.MaxHotels, ct);
        var reasons = TourRecommendationRules.HotelReasons(next);
        return rows.Select(hotel => new RecommendedHotelDto(hotel, reasons)).ToList();
    }

    private async Task<IReadOnlyList<RecommendedFlightDto>> FlightsAsync(BookableDeparture next, CancellationToken ct)
    {
        var fromUtc = VietnamClock.StartOfDayUtc(next.Date.AddDays(-TourRecommendationRules.FlightLeadDays));
        var toUtc = VietnamClock.StartOfDayUtc(next.Date);
        var offers = await flights.ListArrivalsAsync(next.CityId, fromUtc, toUtc, clock.UtcNow, ct);
        return TourRecommendationRules.PickFlights(offers, next)
            .Select(offer => new RecommendedFlightDto(offer, TourRecommendationRules.FlightReasons(offer, next)))
            .ToList();
    }
}
