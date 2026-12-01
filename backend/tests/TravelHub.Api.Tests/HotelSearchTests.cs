using MySqlConnector;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Features.Hotels;

namespace TravelHub.Api.Tests;

/// <summary>ROADMAP 9.2: hotel filters run on the server, priced for the chosen stay and party.</summary>
public sealed class HotelSearchTests
{
    private static readonly DateOnly Today = new(2026, 12, 1);

    private static HotelSearchQuery Query(string? q = null, DateOnly? checkIn = null, DateOnly? checkOut = null,
        int? guests = null, int? rooms = null, decimal? maxPrice = null, int? stars = null, string? sort = null) =>
        new(q, checkIn, checkOut, guests, rooms, maxPrice, stars, sort, null, null);

    [Fact]
    public void No_filters_price_today_for_one_guest_and_keep_unpriced_hotels()
    {
        var search = HotelSearchRules.Parse(Query(), Today);

        Assert.Equal(HotelStayWindow.Today(Today), search.Window);
        Assert.False(search.HasStay);
        Assert.DoesNotContain("reference_price IS NOT NULL", HotelSearchSql.Filtered(new MySqlCommand(), search));
    }

    [Fact]
    public void A_stay_covers_check_in_to_the_last_night_and_hides_unpriced_hotels()
    {
        var search = HotelSearchRules.Parse(
            Query(" Đà Lạt ", Today.AddDays(3), Today.AddDays(5), guests: 5, rooms: 2, sort: "price_asc"), Today);
        var command = new MySqlCommand();
        var sql = HotelSearchSql.Filtered(command, search);

        Assert.Equal(new HotelStayWindow(Today.AddDays(3), Today.AddDays(4), 5, 2), search.Window);
        Assert.Equal("da lat", search.Text);
        Assert.Contains("reference_price IS NOT NULL", sql);
        Assert.Equal("%da lat%", command.Parameters["@text"].Value);
        Assert.Equal(HotelSort.PriceAscending, search.Sort);
    }

    [Fact]
    public void Guests_default_to_one_per_room()
    {
        var search = HotelSearchRules.Parse(Query(checkIn: Today, checkOut: Today.AddDays(1), rooms: 3), Today);

        Assert.Equal(3, search.Window.Guests);
    }

    [Fact]
    public void Bad_filters_are_refused_with_field_errors()
    {
        var error = Assert.Throws<ApiValidationException>(() => HotelSearchRules.Parse(
            Query(checkIn: Today.AddDays(-1), checkOut: Today.AddDays(40), guests: 1, rooms: 2, maxPrice: -1,
                stars: 6, sort: "cheap"), Today));

        Assert.Equal(["checkIn", "checkOut", "guests", "maxPrice", "sort", "stars"], error.Errors.Keys.Order());
    }

    [Fact]
    public void Dates_come_as_a_pair()
    {
        var error = Assert.Throws<ApiValidationException>(() =>
            HotelSearchRules.Parse(Query(checkIn: Today.AddDays(1)), Today));

        Assert.Equal(["checkIn"], error.Errors.Keys);
    }

    [Fact]
    public void Price_sorts_put_unpriced_hotels_last()
    {
        Assert.StartsWith(" ORDER BY hits.reference_price IS NULL", HotelSearchSql.OrderBy(HotelSort.PriceDescending));
        Assert.Equal(" ORDER BY hits.id", HotelSearchSql.OrderBy(HotelSort.Default));
    }

    [Fact]
    public void Hotel_page_prices_rooms_for_the_stay_or_for_today()
    {
        Assert.Equal(HotelStayWindow.Today(Today),
            HotelSearchRules.ParseWindow(new HotelStayQuery(null, null, null, null), Today));
        Assert.Equal(new HotelStayWindow(Today.AddDays(2), Today.AddDays(4), 2, 1),
            HotelSearchRules.ParseWindow(new HotelStayQuery(Today.AddDays(2), Today.AddDays(5), 2, null), Today));
        var error = Assert.Throws<ApiValidationException>(() =>
            HotelSearchRules.ParseWindow(new HotelStayQuery(Today.AddDays(2), null, null, null), Today));
        Assert.Equal(["checkIn"], error.Errors.Keys);
    }
}
