using TravelHub.Api.Common.Errors;
using TravelHub.Api.Features.Admin.Promotions;
using TravelHub.Api.Features.Bookings;
using TravelHub.Api.Features.Promotions;

namespace TravelHub.Api.Tests;

public sealed class AdminPromotionValidatorTests
{
    private static SavePromotionRequest Request(string type = DiscountType.Percent, decimal value = 10m,
        decimal? cap = 200_000m, string[]? services = null, string[]? tours = null) =>
        new(" tet2027 ", "Ưu đãi Tết", type, value, 1_000_000m, cap, new DateOnly(2027, 1, 1),
            new DateOnly(2027, 2, 28), 100, 1, PromotionStatus.Active, services ?? [ServiceType.Tour], tours);

    private static IReadOnlyDictionary<string, string[]> Errors(SavePromotionRequest request) =>
        Assert.Throws<ApiValidationException>(() => AdminPromotionValidator.Promotion(request)).Errors;

    [Fact]
    public void A_valid_code_is_upper_cased_and_a_percent_keeps_its_cap()
    {
        var promo = AdminPromotionValidator.Promotion(Request());
        Assert.Equal("TET2027", promo.Code);
        Assert.Equal(200_000m, promo.MaxDiscountAmount);
        Assert.Equal([ServiceType.Tour], promo.ServiceTypes);
        Assert.Empty(promo.TourCodes);
    }

    [Fact]
    public void A_fixed_amount_drops_the_cap_and_a_percent_stays_between_1_and_100()
    {
        Assert.Null(AdminPromotionValidator.Promotion(Request(DiscountType.Fixed, 300_000m)).MaxDiscountAmount);
        Assert.Contains("discountValue", Errors(Request(value: 101)).Keys);
        Assert.Contains("discountValue", Errors(Request(DiscountType.Fixed, 0)).Keys);
    }

    [Fact]
    public void Tour_codes_are_normalized_and_need_the_tour_service()
    {
        var promo = AdminPromotionValidator.Promotion(Request(services: [ServiceType.Tour, ServiceType.Hotel],
            tours: [" sh-mb-001 ", "SH-MB-001", "", "SEA001"]));
        Assert.Equal(["SH-MB-001", "SEA001"], promo.TourCodes);
        Assert.Contains("tourCodes", Errors(Request(services: [ServiceType.Hotel], tours: ["SEA001"])).Keys);
        Assert.Contains("serviceTypes", Errors(Request(services: [])).Keys);
    }

    [Fact]
    public void Codes_dates_and_limits_are_checked()
    {
        var bad = new SavePromotionRequest("ab", "x", "bogus", 0m, -1m, 0m, new DateOnly(2027, 2, 1),
            new DateOnly(2027, 1, 1), 0, 0, "deleted", [ServiceType.Tour], null);
        Assert.Equal(new[] { "code", "discountType", "endDate", "maxDiscountAmount", "minOrderTotal",
            "perCustomerLimit", "quota", "status", "title" }, Errors(bad).Keys.Order());
    }
}
