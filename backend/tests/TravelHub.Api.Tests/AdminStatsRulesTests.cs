using TravelHub.Api.Common.Errors;
using TravelHub.Api.Features.AdminStats;

namespace TravelHub.Api.Tests;

/// <summary>Periods, chart buckets, the revenue formula and comparisons of /admin/thong-ke.</summary>
public sealed class AdminStatsRulesTests
{
    private static readonly DateOnly Today = new(2026, 12, 11);

    [Fact]
    public void Default_period_is_the_last_30_days_and_the_previous_one_is_just_before()
    {
        var period = AdminStatsRules.Period(null, null, Today);
        Assert.Equal((new DateOnly(2026, 11, 12), Today), (period.From, period.To));
        var previous = AdminStatsRules.Previous(period);
        Assert.Equal((new DateOnly(2026, 10, 13), new DateOnly(2026, 11, 11)), (previous.From, previous.To));
        Assert.Equal(period.Days, previous.Days);
    }

    [Fact]
    public void Periods_are_vietnamese_days_in_utc()
    {
        var period = AdminStatsRules.Period(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 1), Today);
        Assert.Equal(new DateTime(2026, 11, 30, 17, 0, 0, DateTimeKind.Utc), period.StartUtc);
        Assert.Equal(new DateTime(2026, 12, 1, 17, 0, 0, DateTimeKind.Utc), period.EndUtc);
    }

    [Fact]
    public void A_backwards_or_too_long_period_is_refused()
    {
        Assert.Throws<ApiValidationException>(() => AdminStatsRules.Period(Today, Today.AddDays(-1), Today));
        Assert.Throws<ApiValidationException>(() => AdminStatsRules.Period(Today.AddDays(-400), Today, Today));
    }

    [Fact]
    public void Two_months_chart_by_day_and_longer_by_month_with_empty_buckets_kept()
    {
        var days = AdminStatsRules.Period(new DateOnly(2026, 12, 9), Today, Today);
        Assert.Equal(["2026-12-09", "2026-12-10", "2026-12-11"], AdminStatsRules.Buckets(days));
        Assert.Equal("%Y-%m-%d", AdminStatsRules.SqlBucketFormat(days));
        var year = AdminStatsRules.Period(new DateOnly(2026, 1, 1), Today, Today);
        Assert.Equal(12, AdminStatsRules.Buckets(year).Count);
        Assert.Equal("2026-01", AdminStatsRules.Buckets(year)[0]);
        Assert.Equal("%Y-%m", AdminStatsRules.SqlBucketFormat(year));
    }

    [Fact]
    public void Revenue_is_collected_minus_refunded_and_may_go_negative()
    {
        Assert.Equal(700_000m, AdminStatsRules.NetRevenue(1_000_000m, 300_000m));
        Assert.Equal(-200_000m, AdminStatsRules.NetRevenue(0m, 200_000m));
    }

    [Fact]
    public void Change_needs_a_base_and_reads_against_a_negative_one_by_its_size()
    {
        Assert.Null(AdminStatsRules.Change(500m, 0m));
        Assert.Equal(50m, AdminStatsRules.Change(150m, 100m));
        Assert.Equal(150m, AdminStatsRules.Change(50m, -100m));
        Assert.Null(AdminStatsRules.Share(0, 0));
        Assert.Equal(33.3m, AdminStatsRules.Share(1, 3));
        Assert.Null(AdminStatsRules.Average(0m, 0));
    }

    [Fact]
    public void Service_filter_accepts_known_types_only()
    {
        Assert.Null(AdminStatsRules.ServiceType(" "));
        Assert.Equal("tour", AdminStatsRules.ServiceType("Tour"));
        Assert.Throws<ApiException>(() => AdminStatsRules.ServiceType("cruise"));
    }
}
