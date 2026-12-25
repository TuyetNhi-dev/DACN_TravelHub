using System.Text.RegularExpressions;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Features.Admin.Departures;
using TravelHub.Api.Features.Cart;
using TravelHub.Api.Features.Tours;

namespace TravelHub.Api.Tests;

/// <summary>
/// "Đảm bảo khởi hành" (guaranteed) keeps selling; "Chốt danh sách / Ngừng bán" (closed) takes nobody else.
/// </summary>
public sealed partial class DepartureSalesRulesTests
{
    private static readonly DateOnly Today = new(2026, 12, 1);
    private static readonly DateOnly Leave = new(2026, 12, 5);
    private static readonly DateOnly Back = new(2026, 12, 7);

    [Fact]
    public void Labels_say_what_each_status_means()
    {
        Assert.Equal("Đảm bảo khởi hành", DepartureRules.Label(DepartureStatus.Guaranteed));
        Assert.Equal("Chốt danh sách / Ngừng bán", DepartureRules.Label(DepartureStatus.Closed));
    }

    [Theory]
    [InlineData(DepartureStatus.Open, true)]
    [InlineData(DepartureStatus.Guaranteed, true)]
    [InlineData(DepartureStatus.Closed, false)]
    [InlineData(DepartureStatus.InProgress, false)]
    [InlineData(DepartureStatus.Cancelled, false)]
    public void Guaranteed_departures_stay_on_sale(string status, bool sellable)
    {
        Assert.Equal(sellable, DepartureStatus.IsSellable(status));
        var row = new TourDepartureRow("1", "Hà Nội", Leave, Back, 20, 5, 1_000_000m, null, status);
        Assert.Equal(sellable, TourService.IsBookable(row, Today));
    }

    [Fact]
    public void A_cart_line_on_a_guaranteed_departure_is_still_available()
    {
        var departure = new CartDepartureRow("1", "2", "SEA001", "Hạ Long", "published", "Hạ Long", null, null,
            "Hà Nội", Leave, Back, 20, 5, 1_000_000m, null, DepartureStatus.Guaranteed);
        Assert.Equal(CartItemStatus.Ok, CartRules.Status(departure, new CartChoice(1, 2, 0), 1_000_000m, null,
            Today));
    }

    [Fact]
    public void No_customer_query_filters_on_open_alone()
    {
        // Every sale query must accept guaranteed departures too; the only literal 'open' left is the INSERT default.
        var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../src/TravelHub.Api"));
        var offenders = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                && !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .Where(file => OpenOnly().IsMatch(File.ReadAllText(file)))
            .Select(Path.GetFileName).ToList();
        Assert.Empty(offenders);
    }

    [GeneratedRegex(@"status\s*=\s*'open'")]
    private static partial Regex OpenOnly();

    private static string? Guarantee(int paidGuests, int minGuests, string? reason = null) =>
        DepartureRules.CheckTransition(DepartureStatus.Open, DepartureStatus.Guaranteed, Leave, Back, Today, reason,
            paidGuests, minGuests);

    [Fact]
    public void Guaranteeing_with_enough_paid_guests_needs_no_reason()
    {
        Assert.Null(Guarantee(paidGuests: 10, minGuests: 10));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("    ")]
    [InlineData("abc")]
    public void Guaranteeing_under_the_minimum_needs_a_reason(string? reason)
    {
        var error = Assert.Throws<ApiValidationException>(() => Guarantee(3, 10, reason));
        Assert.Contains("reason", error.Errors.Keys);
    }

    [Fact]
    public void Guaranteeing_under_the_minimum_keeps_the_trimmed_reason()
    {
        Assert.Equal("Công ty quyết định đi", Guarantee(3, 10, "  Công ty quyết định đi "));
        Assert.Throws<ApiValidationException>(() => Guarantee(3, 10, new string('x', 501)));
    }

    [Fact]
    public void A_guaranteed_departure_can_close_its_list_and_a_closed_one_can_start()
    {
        Assert.Null(DepartureRules.CheckTransition(DepartureStatus.Guaranteed, DepartureStatus.Closed, Leave, Back,
            Today, null));
        Assert.Null(DepartureRules.CheckTransition(DepartureStatus.Closed, DepartureStatus.InProgress, Leave, Back,
            Leave, null));
    }

    [Theory]
    [InlineData(DepartureStatus.InProgress)]
    [InlineData(DepartureStatus.Completed)]
    [InlineData(DepartureStatus.Cancelled)]
    public void Running_finished_or_cancelled_departures_cannot_be_edited(string status)
    {
        Assert.Equal(409, Assert.Throws<ApiException>(() => DepartureRules.EnsureEditable(status)).StatusCode);
    }

    [Theory]
    [InlineData(DepartureStatus.Open)]
    [InlineData(DepartureStatus.Closed)]
    [InlineData(DepartureStatus.Guaranteed)]
    public void Departures_before_the_trip_can_be_edited(string status)
    {
        DepartureRules.EnsureEditable(status);
    }
}
