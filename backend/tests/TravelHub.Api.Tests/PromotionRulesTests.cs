using TravelHub.Api.Features.Bookings;
using TravelHub.Api.Features.Promotions;

namespace TravelHub.Api.Tests;

public sealed class PromotionRulesTests
{
    private static readonly DateTime Now = new(2026, 12, 4, 3, 0, 0, DateTimeKind.Utc);

    private static PromotionRow Promo(string type = DiscountType.Percent, decimal value = 10, decimal? min = null,
        decimal? cap = null, int? quota = null, int used = 0, int? perCustomer = null,
        string status = PromotionStatus.Active, PromotionTarget[]? targets = null) =>
        new(1, "TET2027", type, value, min, cap, Now.AddDays(-1), Now.AddDays(30), quota, used, perCustomer, status,
            targets ?? [new PromotionTarget(ServiceType.Tour, null)]);

    private static PromotionCheck Check(PromotionRow promo, decimal subtotal = 2_000_000m, int uses = 0,
        string service = ServiceType.Tour, ulong? tourId = 5) =>
        PromotionRules.Evaluate(promo, service, tourId, subtotal, uses, Now);

    [Fact]
    public void A_percent_is_rounded_and_capped_a_fixed_amount_taken_as_is()
    {
        Assert.Equal(200_000m, Check(Promo()).Discount);
        Assert.Equal(150_000m, Check(Promo(cap: 150_000m)).Discount);
        Assert.Equal(300_000m, Check(Promo(DiscountType.Fixed, 300_000m)).Discount);
        Assert.Equal(1_235m, Check(Promo(value: 10), subtotal: 12_345m).Discount);
    }

    [Fact]
    public void An_order_always_keeps_something_to_pay()
    {
        Assert.Equal(1_990_000m, Check(Promo(DiscountType.Fixed, 5_000_000m)).Discount);
        Assert.Contains("quá nhỏ", Check(Promo(DiscountType.Fixed, 50_000m), subtotal: 10_000m).Problem);
    }

    [Fact]
    public void Status_dates_quota_and_per_customer_limit_are_enforced()
    {
        Assert.Contains("chưa có hiệu lực", Check(Promo(status: PromotionStatus.Paused)).Problem);
        Assert.Contains("chưa có hiệu lực", Check(Promo(status: PromotionStatus.Draft)).Problem);
        Assert.Contains("hết lượt", Check(Promo(quota: 100, used: 100)).Problem);
        Assert.Null(Check(Promo(quota: 100, used: 99)).Problem);
        Assert.Contains("hết số lần", Check(Promo(perCustomer: 1), uses: 1).Problem);
        Assert.Contains("đơn từ 3.000.000", Check(Promo(min: 3_000_000m)).Problem);
        var expired = Promo() with { EndAtUtc = Now };
        Assert.Contains("hết hạn", Check(expired).Problem);
    }

    [Fact]
    public void Targets_cover_a_whole_service_or_listed_tours_only()
    {
        var hotelsOnly = Promo(targets: [new PromotionTarget(ServiceType.Hotel, null)]);
        Assert.Contains("không áp dụng", Check(hotelsOnly).Problem);
        Assert.Null(Check(hotelsOnly, service: ServiceType.Hotel, tourId: null).Problem);
        var twoTours = Promo(targets:
            [new PromotionTarget(ServiceType.Tour, 5), new PromotionTarget(ServiceType.Tour, 9)]);
        Assert.Null(Check(twoTours, tourId: 9).Problem);
        Assert.Contains("không áp dụng", Check(twoTours, tourId: 6).Problem);
    }

    [Fact]
    public void Codes_are_compared_without_case_or_spaces() =>
        Assert.Equal("TET2027", PromotionRules.Normalize("  tet2027 "));
}
