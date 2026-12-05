using System.Globalization;
using TravelHub.Api.Features.Flights;

namespace TravelHub.Api.Features.Recommendations;

/// <summary>
/// Scoring for ROADMAP 9.3. Each matching criterion adds its weight and one reason; there is no model to train,
/// so tuning means editing the weights below. Weights are ordered so the reason list reads strongest first.
/// </summary>
public static class TourRecommendationRules
{
    public const int SameDestinationWeight = 40;
    public const int SharedCollectionWeight = 30;
    public const int SameMonthWeight = 15;
    public const int SimilarDurationWeight = 10;
    public const int SameDepartureCityWeight = 10;
    public const int SameCategoryWeight = 5;

    /// <summary>Below this a tour only shares weak traits (city, tier) and is not worth suggesting.</summary>
    public const int MinScore = 20;
    public const int MaxTours = 4;
    public const int MaxHotels = 3;
    public const int MaxFlights = 3;
    public const int MaxReasons = 3;
    /// <summary>Durations this many days apart still count as similar.</summary>
    public const int DurationTolerance = 1;
    /// <summary>Flights land in the departure city during the days before the tour leaves, never on the day.</summary>
    public const int FlightLeadDays = 2;

    /// <summary>Bookable tours other than the anchor, best first; ties go to the sooner departure, then id.</summary>
    public static IReadOnlyList<ScoredTour> RankTours(TourProfile anchor, IEnumerable<TourProfile> candidates) =>
        candidates
            .Where(c => c.Id != anchor.Id && c.Departures.Count > 0)
            .Select(c => (Profile: c, Scored: Score(anchor, c)))
            .Where(x => x.Scored.Score >= MinScore)
            .OrderByDescending(x => x.Scored.Score)
            .ThenBy(x => x.Profile.Departures[0].Date)
            .ThenBy(x => x.Profile.Id)
            .Take(MaxTours)
            .Select(x => x.Scored)
            .ToList();

    public static ScoredTour Score(TourProfile anchor, TourProfile candidate)
    {
        var matches = new List<(int Weight, string Reason)>();
        if (candidate.DestinationId == anchor.DestinationId)
            matches.Add((SameDestinationWeight, $"Cùng điểm đến {candidate.Destination}"));
        if (candidate.Collections.FirstOrDefault(anchor.Collections.Contains) is { } collection)
            matches.Add((SharedCollectionWeight, $"Cùng bộ sưu tập “{collection}”"));
        if (SameMonthDeparture(anchor, candidate) is { } month)
            matches.Add((SameMonthWeight,
                $"Có lịch khởi hành tháng {month.ToString("M/yyyy", CultureInfo.InvariantCulture)}"));
        if (Math.Abs(candidate.DurationDays - anchor.DurationDays) <= DurationTolerance)
            matches.Add((SimilarDurationWeight, $"Thời lượng tương tự ({candidate.DurationDays} ngày)"));
        if (SharedDepartureCity(anchor, candidate) is { } city)
            matches.Add((SameDepartureCityWeight, $"Cũng khởi hành từ {city}"));
        if (candidate.CategoryId is not null && candidate.CategoryId == anchor.CategoryId)
            matches.Add((SameCategoryWeight, $"Cùng hạng {candidate.Category}"));
        var reasons = matches.OrderByDescending(m => m.Weight).Take(MaxReasons).Select(m => m.Reason).ToList();
        return new ScoredTour(candidate.Id, matches.Sum(m => m.Weight), reasons);
    }

    /// <summary>The month of the anchor's next departure, when the candidate also leaves that month.</summary>
    private static DateOnly? SameMonthDeparture(TourProfile anchor, TourProfile candidate)
    {
        if (anchor.Departures.Count == 0) return null;
        var next = anchor.Departures[0].Date;
        return candidate.Departures.Any(d => d.Date.Year == next.Year && d.Date.Month == next.Month)
            ? new DateOnly(next.Year, next.Month, 1)
            : null;
    }

    private static string? SharedDepartureCity(TourProfile anchor, TourProfile candidate)
    {
        var cities = anchor.Departures.Select(d => d.CityId).ToHashSet();
        return candidate.Departures.FirstOrDefault(d => cities.Contains(d.CityId))?.City;
    }

    /// <summary>The night before the tour leaves, in the city it leaves from.</summary>
    public static DateOnly HotelNight(BookableDeparture departure) => departure.Date.AddDays(-1);

    public static IReadOnlyList<string> HotelReasons(BookableDeparture departure) =>
    [
        $"Ở {departure.City}, nơi tour khởi hành",
        $"Giá tham khảo đêm {Short(HotelNight(departure))}, trước ngày đi",
    ];

    /// <summary>
    /// One flight per origin city (offers arrive deals first, then by price), never from the departure city itself:
    /// a customer already there needs no flight.
    /// </summary>
    public static IReadOnlyList<FlightOfferDto> PickFlights(IEnumerable<FlightOfferDto> offers,
        BookableDeparture departure) =>
        offers
            .Where(o => !string.Equals(o.OriginCity, departure.City, StringComparison.OrdinalIgnoreCase))
            .DistinctBy(o => o.OriginCity)
            .Take(MaxFlights)
            .ToList();

    public static IReadOnlyList<string> FlightReasons(FlightOfferDto offer, BookableDeparture departure)
    {
        var reasons = new List<string>
        {
            $"Bay tới {departure.City}, nơi tour khởi hành ngày {Short(departure.Date)}",
        };
        if (offer.RemainingSeats is { } seats)
            reasons.Add($"Vé deal SàiHành: xác nhận ngay, còn {seats} ghế");
        return reasons;
    }

    private static string Short(DateOnly date) => date.ToString("dd/MM", CultureInfo.InvariantCulture);
}
