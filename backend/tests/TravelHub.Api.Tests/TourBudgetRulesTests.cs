using TravelHub.Api.Common.Errors;
using TravelHub.Api.Features.Tours;

namespace TravelHub.Api.Tests;

public sealed class TourBudgetRulesTests
{
    private static readonly DateOnly Today = new(2026, 12, 6);

    private static BudgetDepartureRow Row(ulong tour, decimal adult, int dayOffset = 20, int seats = 10,
        decimal? child = null, decimal? infant = null, int days = 3, string city = "TP. Hồ Chí Minh",
        string? id = null) =>
        new(tour, id ?? $"{tour}-{dayOffset}", Today.AddDays(dayOffset), city, seats, days, adult, child, infant);

    private static TourBudgetSearch Search(decimal budget, int adults = 2, int children = 0, int infants = 0,
        string? region = null, DateOnly? month = null) => new(budget, adults, children, infants, region, month);

    [Fact]
    public void A_total_exactly_on_budget_fits_with_nothing_left()
    {
        var ranking = TourBudgetRules.Rank([Row(1, 5_000_000)], Search(10_000_000), Today);
        var pick = Assert.Single(ranking.Fits);
        Assert.Equal((10_000_000m, 0m), (pick.Total, pick.Difference));
        Assert.Empty(ranking.Stretch);
    }

    [Fact]
    public void Up_to_ten_percent_over_is_a_stretch_with_the_overrun_stated()
    {
        var ranking = TourBudgetRules.Rank([Row(1, 5_500_000), Row(2, 5_600_000)], Search(10_000_000), Today);
        Assert.Empty(ranking.Fits);
        var pick = Assert.Single(ranking.Stretch);
        Assert.Equal((1UL, -1_000_000m), (pick.Departure.TourId, pick.Difference));
        Assert.Contains("vượt 1.000.000 ₫", pick.Reason);
    }

    [Fact]
    public void Departure_date_shows_the_year_only_outside_the_current_one()
    {
        Assert.Equal("26/12", TourBudgetRules.DepartureLabel(new DateOnly(2026, 12, 26), new DateOnly(2026, 12, 6)));
        Assert.Equal("10/01/2027",
            TourBudgetRules.DepartureLabel(new DateOnly(2027, 1, 10), new DateOnly(2026, 12, 6)));
    }

    [Fact]
    public void Children_and_infants_use_their_own_fares_like_a_booking()
    {
        var search = Search(10_000_000, adults: 2, children: 1, infants: 1);
        var row = Row(1, 3_000_000, child: 2_000_000, infant: 500_000);
        Assert.Equal(8_500_000m, TourBudgetRules.Total(row, search));
        // No child fare on the departure: the child pays the adult fare, as BookingPricing does.
        Assert.Equal(9_500_000m, TourBudgetRules.Total(row with { ChildPrice = null }, search));
        var pick = Assert.Single(TourBudgetRules.Rank([row], search, Today).Fits);
        Assert.Equal("Tổng dự kiến 8.500.000 ₫ cho 2 người lớn + 1 trẻ em + 1 em bé · còn dư 1.500.000 ₫ · "
            + "khởi hành 26/12", pick.Reason);
    }

    [Fact]
    public void Departures_without_infant_fare_are_skipped_when_the_party_has_a_baby()
    {
        var ranking = TourBudgetRules.Rank([Row(1, 1_000_000, infant: null)], Search(10_000_000, infants: 1),
            Today);
        Assert.Empty(ranking.Fits);
    }

    [Fact]
    public void Too_few_seats_or_a_past_or_same_day_departure_is_never_suggested()
    {
        var rows = new[]
        {
            Row(1, 1_000_000, seats: 2),
            Row(2, 1_000_000, dayOffset: 0),
            Row(3, 1_000_000, dayOffset: -3),
            Row(4, 1_000_000, seats: 3),
        };
        var ranking = TourBudgetRules.Rank(rows, Search(10_000_000, adults: 2, children: 1), Today);
        Assert.Equal(4UL, Assert.Single(ranking.Fits).Departure.TourId);
        // Infants take no seat: 3 seats still hold 2 adults + 1 child + 2 infants (with an infant fare).
        Assert.True(TourBudgetRules.Fits(rows[3] with { InfantPrice = 100_000 },
            Search(10_000_000, adults: 2, children: 1, infants: 2), Today));
    }

    [Fact]
    public void Each_tour_appears_once_with_the_departure_using_most_of_the_budget()
    {
        var rows = new[]
        {
            Row(1, 4_000_000, dayOffset: 10, id: "a"),
            Row(1, 4_800_000, dayOffset: 30, id: "b"),
            Row(1, 5_200_000, dayOffset: 40, id: "c"),
        };
        var ranking = TourBudgetRules.Rank(rows, Search(10_000_000), Today);
        Assert.Equal("b", Assert.Single(ranking.Fits).Departure.DepartureId);
        Assert.Empty(ranking.Stretch);
    }

    [Fact]
    public void Fits_rank_by_budget_used_then_longer_trip_then_sooner_date_and_cap_at_eight()
    {
        var rows = new List<BudgetDepartureRow>
        {
            Row(1, 4_000_000, days: 3),
            Row(2, 4_000_000, days: 5),
            Row(3, 4_000_000, days: 5, dayOffset: 10),
            Row(4, 4_900_000, days: 1),
        };
        rows.AddRange(Enumerable.Range(10, 10).Select(i => Row((ulong)i, 1_000_000)));
        var fits = TourBudgetRules.Rank(rows, Search(10_000_000), Today).Fits;
        Assert.Equal(TourBudgetRules.MaxFits, fits.Count);
        Assert.Equal([4UL, 3UL, 2UL, 1UL], fits.Take(4).Select(pick => pick.Departure.TourId));
    }

    [Fact]
    public void Region_and_month_filters_apply()
    {
        var rows = new[]
        {
            Row(1, 1_000_000, city: "Hà Nội", dayOffset: 30),
            Row(2, 1_000_000, city: "TP. Hồ Chí Minh", dayOffset: 30),
            Row(3, 1_000_000, city: "TP. Hồ Chí Minh", dayOffset: 60),
        };
        var month = new DateOnly(2027, 1, 1);
        var fits = TourBudgetRules.Rank(rows, Search(10_000_000, region: "hcm", month: month), Today).Fits;
        Assert.Equal(2UL, Assert.Single(fits).Departure.TourId);
    }

    [Theory]
    [InlineData("400000", "2", "budget")]
    [InlineData("600000000", "2", "budget")]
    [InlineData("mười triệu", "2", "budget")]
    [InlineData("10000000", "0", "adults")]
    [InlineData("10000000", "-1", "adults")]
    [InlineData("10000000", "21", "adults")]
    public void Bad_budget_or_party_is_a_400_in_vietnamese(string budget, string adults, string field)
    {
        var error = Assert.Throws<ApiValidationException>(() =>
            TourBudgetRules.Validate(new TourBudgetQuery(budget, adults, null, null, null, null), Today));
        Assert.True(error.Errors.ContainsKey(field), string.Join(",", error.Errors.Keys));
    }

    [Fact]
    public void Infants_beyond_adults_and_bad_region_or_month_are_refused()
    {
        var error = Assert.Throws<ApiValidationException>(() => TourBudgetRules.Validate(
            new TourBudgetQuery("10000000", "1", "0", "2", "mars", "2026-11"), Today));
        Assert.Equal(["departure", "infants", "month"], error.Errors.Keys.Order());
    }

    [Fact]
    public void Formatted_amounts_and_defaults_are_accepted()
    {
        var search = TourBudgetRules.Validate(
            new TourBudgetQuery("10.000.000", null, null, null, "hcm", "2027-01"), Today);
        Assert.Equal((10_000_000m, 1, 0, 0, "hcm", new DateOnly(2027, 1, 1)),
            (search.Budget, search.Adults, search.Children, search.Infants, search.Region, search.Month));
    }

    [Fact]
    public void Destination_is_normalized_like_the_public_search_and_limited_in_length()
    {
        var search = TourBudgetRules.Validate(new TourBudgetQuery("10000000", "1", null, null, null, null, " Đà Lạt "),
            Today);
        Assert.Equal("da lat", search.Text);
        Assert.Null(TourBudgetRules.Validate(new TourBudgetQuery("10000000", "1", null, null, null, null, " "), Today)
            .Text);
        var error = Assert.Throws<ApiValidationException>(() => TourBudgetRules.Validate(
            new TourBudgetQuery("10000000", "1", null, null, null, null, new string('a', 101)), Today));
        Assert.Equal(["q"], error.Errors.Keys);
    }
}
