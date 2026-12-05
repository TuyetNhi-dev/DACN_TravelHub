using TravelHub.Api.Features.Flights;
using TravelHub.Api.Features.Recommendations;
using static TravelHub.Api.Features.Recommendations.TourRecommendationRules;

namespace TravelHub.Api.Tests;

/// <summary>ROADMAP 9.3: rule-based suggestions on the tour page (docs/architecture/suggestions-9.3.md).</summary>
public sealed class TourRecommendationRulesTests
{
    private const ulong DaNang = 30, HaNoi = 8, SaPa = 21;
    private static readonly DateOnly Dec12 = new(2026, 12, 12);

    private static BookableDeparture Leaves(DateOnly date, ulong cityId = HaNoi, string city = "Hà Nội") =>
        new(date, cityId, city);

    private static TourProfile Tour(ulong id, ulong destinationId = DaNang, string destination = "Đà Nẵng",
        int days = 3, ulong? categoryId = 2, string[]? collections = null, BookableDeparture[]? departures = null) =>
        new(id, destinationId, destination, categoryId, categoryId is null ? null : "Tiêu chuẩn", days,
            collections ?? [], departures ?? [Leaves(Dec12)]);

    [Fact]
    public void Every_matching_criterion_adds_its_weight_and_the_strongest_reasons_come_first()
    {
        var anchor = Tour(1, collections: ["Biển hè"]);
        var candidate = Tour(2, collections: ["Biển hè"], departures: [Leaves(new DateOnly(2026, 12, 20))]);

        var scored = Score(anchor, candidate);

        Assert.Equal(SameDestinationWeight + SharedCollectionWeight + SameMonthWeight + SimilarDurationWeight
            + SameDepartureCityWeight + SameCategoryWeight, scored.Score);
        Assert.Equal(["Cùng điểm đến Đà Nẵng", "Cùng bộ sưu tập “Biển hè”", "Có lịch khởi hành tháng 12/2026"],
            scored.Reasons);
    }

    [Fact]
    public void A_tour_sharing_only_weak_traits_is_not_suggested()
    {
        var anchor = Tour(1, days: 3);
        // Same departure city and tier only: 15 points, under MinScore.
        var weak = Tour(2, destinationId: SaPa, destination: "Sa Pa", days: 6,
            departures: [Leaves(new DateOnly(2027, 1, 5))]);

        Assert.True(Score(anchor, weak).Score < MinScore);
        Assert.Empty(RankTours(anchor, [anchor, weak]));
    }

    [Fact]
    public void The_tour_itself_and_tours_without_a_bookable_departure_are_left_out()
    {
        var anchor = Tour(1);
        var soldOut = Tour(2, departures: []);

        Assert.Empty(RankTours(anchor, [anchor, soldOut]));
    }

    [Fact]
    public void Ranking_keeps_the_best_four_with_ties_going_to_the_sooner_departure()
    {
        var anchor = Tour(1);
        var candidates = Enumerable.Range(2, 6)
            .Select(i => Tour((ulong)i, departures: [Leaves(Dec12.AddDays(10 - i))]))
            .ToList();

        var ranked = RankTours(anchor, candidates);

        Assert.Equal(MaxTours, ranked.Count);
        Assert.Equal([7UL, 6UL, 5UL, 4UL], ranked.Select(r => r.TourId));
    }

    [Fact]
    public void Hotels_are_for_the_night_before_in_the_departure_city()
    {
        var departure = Leaves(Dec12);

        Assert.Equal(new DateOnly(2026, 12, 11), HotelNight(departure));
        Assert.Equal(["Ở Hà Nội, nơi tour khởi hành", "Giá tham khảo đêm 11/12, trước ngày đi"],
            HotelReasons(departure));
    }

    [Fact]
    public void Flights_never_leave_from_the_departure_city_and_keep_one_per_origin()
    {
        var departure = Leaves(Dec12);
        var offers = new[]
        {
            Offer("1", "TP. Hồ Chí Minh", 900_000, seats: 4),
            Offer("2", "TP. Hồ Chí Minh", 800_000),
            Offer("3", "Hà Nội", 500_000),
            Offer("4", "Đà Nẵng", 700_000),
            Offer("5", "Cần Thơ", 750_000),
            Offer("6", "Phú Quốc", 760_000),
        };

        var picked = PickFlights(offers, departure);

        Assert.Equal(["1", "4", "5"], picked.Select(o => o.OfferId));
    }

    [Fact]
    public void Only_a_deal_promises_instant_confirmation_and_seats()
    {
        var departure = Leaves(Dec12);

        Assert.Equal(["Bay tới Hà Nội, nơi tour khởi hành ngày 12/12"],
            FlightReasons(Offer("1", "Đà Nẵng", 700_000), departure));
        Assert.Equal(["Bay tới Hà Nội, nơi tour khởi hành ngày 12/12", "Vé deal SàiHành: xác nhận ngay, còn 4 ghế"],
            FlightReasons(Offer("2", "Đà Nẵng", 700_000, seats: 4), departure));
    }

    private static FlightOfferDto Offer(string id, string originCity, decimal price, int? seats = null) => new(
        "f" + id, id, "VN" + id, "Vietnam Airlines", "VN", "XXX", originCity, "HAN", "Hà Nội",
        new DateTime(2026, 12, 11, 1, 0, 0, DateTimeKind.Utc), new DateTime(2026, 12, 11, 3, 0, 0, DateTimeKind.Utc),
        120, CabinClass.Economy, price, null, null, null, seats);
}
