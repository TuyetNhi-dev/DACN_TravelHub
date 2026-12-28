using Microsoft.Extensions.Configuration;
using TravelHub.Api.Features.RevenueManagement;

namespace TravelHub.Api.Tests;

public sealed class FareClassRulesTests
{
    private static readonly DateOnly Today = new(2027, 1, 1);
    private static readonly DateOnly Departure = Today.AddDays(40);

    private static DepartureFareClass[] Classes(int saverProtection = 0, int superProtection = 0) =>
    [
        new(FareClassCodes.Standard, 0, 1m, null, 0),
        new("saver", 1, 0.85m, 14, saverProtection),
        new("super_saver", 2, 0.70m, 30, superProtection),
    ];

    [Fact]
    public void The_cheapest_class_open_for_the_party_wins()
    {
        Assert.Equal("super_saver", FareClassRules.Choose(Classes(), 20, 2, Departure, Today)!.Code);
        // 20 seats left, 12 kept for the two dearer classes: 8 guests still fit the cheapest class, 9 do not.
        Assert.Equal("super_saver", FareClassRules.Choose(Classes(4, 12), 20, 8, Departure, Today)!.Code);
        Assert.Equal("saver", FareClassRules.Choose(Classes(4, 12), 20, 9, Departure, Today)!.Code);
        Assert.Equal(FareClassCodes.Standard, FareClassRules.Choose(Classes(4, 12), 20, 17, Departure, Today)!.Code);
        Assert.Null(FareClassRules.Choose([], 20, 1, Departure, Today));
    }

    [Theory]
    [InlineData(30, "super_saver")]
    [InlineData(29, "saver")]
    [InlineData(14, "saver")]
    [InlineData(13, FareClassCodes.Standard)]
    public void A_class_sells_up_to_and_including_its_last_purchase_day(int daysBefore, string expected)
    {
        var departure = Today.AddDays(daysBefore);
        Assert.Equal(expected, FareClassRules.Choose(Classes(), 20, 1, departure, Today)!.Code);
    }

    [Fact]
    public void Last_purchase_day_and_seats_available()
    {
        var classes = Classes(4, 12);
        Assert.Equal(Departure.AddDays(-30), FareClassRules.LastPurchaseDate(classes[2], Departure));
        Assert.Null(FareClassRules.LastPurchaseDate(classes[0], Departure));
        Assert.Equal(8, FareClassRules.SeatsAvailable(classes[2], 20, Departure, Today));
        Assert.Equal(0, FareClassRules.SeatsAvailable(classes[2], 10, Departure, Today));
        Assert.Equal(0, FareClassRules.SeatsAvailable(classes[2], 20, Today.AddDays(29), Today));
    }

    [Fact]
    public void A_class_closed_by_its_limit_marks_the_departure_as_protecting_but_one_past_its_date_does_not()
    {
        Assert.Equal(FareClassState.AtLimit, FareClassRules.State(Classes(4, 12)[2], 12, Departure, Today));
        Assert.True(FareClassRules.IsProtecting(Classes(4, 12), 12, Departure, Today));
        Assert.Equal(FareClassState.SalesEnded, FareClassRules.State(Classes()[2], 20, Today.AddDays(10), Today));
        Assert.False(FareClassRules.IsProtecting(Classes(), 20, Today.AddDays(10), Today));
        Assert.False(FareClassRules.IsProtecting(Classes(4, 12), 0, Departure, Today));
    }

    [Fact]
    public void Class_fares_round_to_the_nearest_thousand_and_infants_keep_theirs()
    {
        Assert.Equal(new ClassFares(3_052_000m, 2_542_000m, 500_000m),
            FareClassRules.Fares(3_590_000m, 2_990_000m, 500_000m, 0.85m));
        Assert.Equal(new ClassFares(3_590_500m, null, null), FareClassRules.Fares(3_590_500m, null, null, 1m));
        Assert.Equal(2_513_000m, FareClassRules.Price(3_590_000m, 0.70m));
    }

    [Fact]
    public void Configured_classes_replace_the_defaults_instead_of_adding_to_them()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["RevenueManagement:FareClassesEnabled"] = "true",
            ["RevenueManagement:FareClasses:0:Code"] = "standard",
            ["RevenueManagement:FareClasses:0:PriceRatio"] = "1",
            ["RevenueManagement:FareClasses:1:Code"] = "early",
            ["RevenueManagement:FareClasses:1:PriceRatio"] = "0.9",
            ["RevenueManagement:FareClasses:1:SalesUntilDays"] = "21",
        }).Build();
        var options = configuration.GetSection(RevenueManagementOptions.Section).Get<RevenueManagementOptions>()!;
        Assert.True(options.FareClassesEnabled);
        Assert.Equal(["standard", "early"], options.Classes.Select(c => c.Code));
        Assert.Equal(21, options.Classes[1].SalesUntilDays);
        Assert.Equal(3, new RevenueManagementOptions().Classes.Count);
        Assert.False(new RevenueManagementOptions().FareClassesEnabled);
        Assert.Equal("Siêu tiết kiệm", new RevenueManagementOptions().NameOf("super_saver"));
    }
}
