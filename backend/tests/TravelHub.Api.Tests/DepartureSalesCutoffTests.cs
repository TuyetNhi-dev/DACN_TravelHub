using System.Text.RegularExpressions;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Features.Admin.Departures;
using TravelHub.Api.Features.Cart;
using TravelHub.Api.Features.Tours;

namespace TravelHub.Api.Tests;

/// <summary>
/// Sales close <c>sales_close_days</c> before departure: a departure is on sale while
/// departure_date − today &gt; sales_close_days (migration 026, default 2).
/// </summary>
public sealed partial class DepartureSalesCutoffTests
{
    private static readonly DateOnly Departure = new(2027, 1, 10);

    [Theory]
    [InlineData(7, true)]  // the day before the close day: last day to book
    [InlineData(8, false)] // the close day itself (10 − 8 = 2, not > 2)
    [InlineData(9, false)] // the day after the close day
    public void Sales_stop_on_the_close_day(int todayDay, bool onSale)
    {
        var today = new DateOnly(2027, 1, todayDay);
        Assert.Equal(onSale, DepartureSales.IsOnSale(DepartureStatus.Open, Departure, 2, today));
        Assert.Equal(onSale, DepartureSales.IsOnSale(DepartureStatus.Guaranteed, Departure, 2, today));
        Assert.False(DepartureSales.IsOnSale(DepartureStatus.Closed, Departure, 2, today));
    }

    [Fact]
    public void Zero_close_days_keeps_the_old_rule_of_selling_until_the_day_before()
    {
        Assert.True(DepartureSales.IsOnSale(DepartureStatus.Open, Departure, 0, new DateOnly(2027, 1, 9)));
        Assert.False(DepartureSales.IsOnSale(DepartureStatus.Open, Departure, 0, Departure));
    }

    [Theory]
    [InlineData(2, 7)]
    [InlineData(0, 9)]
    [InlineData(5, 4)]
    public void Last_booking_day_is_shown_to_customers(int closeDays, int lastDay)
    {
        Assert.Equal(new DateOnly(2027, 1, lastDay), DepartureSales.LastBookingDate(Departure, closeDays));
    }

    [Fact]
    public void Tour_page_and_cart_use_the_cutoff()
    {
        var closeDay = new DateOnly(2027, 1, 8);
        var row = new TourDepartureRow("1", "Hà Nội", Departure, Departure.AddDays(2), 20, 5, 1_000_000m, null,
            DepartureStatus.Open, SalesCloseDays: 2);
        Assert.False(TourService.IsBookable(row, closeDay));
        Assert.True(TourService.IsBookable(row, closeDay.AddDays(-1)));

        var cart = new CartDepartureRow("1", "2", "SEA001", "Hạ Long", "published", "Hạ Long", null, null, "Hà Nội",
            Departure, Departure.AddDays(2), 20, 5, 1_000_000m, null, DepartureStatus.Open, SalesCloseDays: 2);
        var choice = new CartChoice(1, 2, 0);
        Assert.Equal(CartItemStatus.Unavailable, CartRules.Status(cart, choice, 1_000_000m, null, closeDay));
        Assert.Equal(CartItemStatus.Ok, CartRules.Status(cart, choice, 1_000_000m, null, closeDay.AddDays(-1)));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(31)]
    public void Close_days_are_between_0_and_30(int days)
    {
        var errors = new ValidationErrors();
        DepartureRules.Terms(new DepartureTermsInput("3", "1", 30, 10, 1_000_000m, null, SalesCloseDays: days),
            errors);
        Assert.Contains("salesCloseDays", Assert.Throws<ApiValidationException>(errors.ThrowIfAny).Errors.Keys);
    }

    [Fact]
    public void Close_days_default_to_two()
    {
        var errors = new ValidationErrors();
        var terms = DepartureRules.Terms(new DepartureTermsInput("3", "1", 30, 10, 1_000_000m, null), errors);
        Assert.False(errors.HasErrors);
        Assert.Equal(2, terms.SalesCloseDays);
    }

    [Fact]
    public void Every_sale_query_uses_the_shared_on_sale_condition()
    {
        // The status list and the cutoff live in DepartureSales.OnSaleSql; a query written by hand would forget one.
        var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../src/TravelHub.Api"));
        var offenders = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                && !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
                && !file.EndsWith("DepartureSales.cs", StringComparison.Ordinal))
            .Where(file => HandWrittenSale().IsMatch(File.ReadAllText(file)))
            .Select(Path.GetFileName).ToList();
        Assert.Empty(offenders);
    }

    [GeneratedRegex(@"status IN \('open', 'guaranteed'\)")]
    private static partial Regex HandWrittenSale();
}
