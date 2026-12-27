using Microsoft.Extensions.Caching.Memory;
using TravelHub.Api.Common.Time;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Admin.Bookings;
using TravelHub.Api.Features.Admin.Departures;
using TravelHub.Api.Features.Auth;
using TravelHub.Api.Features.Bookings;

namespace TravelHub.Api.Features.AdminStats;

/// <summary>
/// /admin/thong-ke: branch managers (their branches) and admins (any scope). Staff are refused: revenue and
/// cancellation rates are business figures. Read-only; cached for a minute per scope and filter.
/// </summary>
public sealed class AdminStatsService(AdminAccessService accessService, AdminStatsRepository repository,
    RefundQueueRepository refunds, UnderMinimumRepository underMinimum, IMemoryCache cache, VietnamClock clock)
{
    public async Task<AdminStatsDto> GetAsync(Account account, AdminStatsQuery query, CancellationToken ct)
    {
        var access = await accessService.RequireManagerAsync(account, ct);
        // Only what the user manages, even when a wider view scope was picked.
        var scope = AdminScopeRules.Select(access, query.Scope, await accessService.BranchesAsync(ct))
            .Intersect(access.Manage);
        var today = clock.Today;
        var period = AdminStatsRules.Period(query.From, query.To, today);
        var serviceType = AdminStatsRules.ServiceType(query.ServiceType);
        var key = CacheKey(scope, period, serviceType, today);
        return (await cache.GetOrCreateAsync(key, entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = AdminStatsRules.CacheFor;
            return BuildAsync(scope, period, serviceType, today, ct);
        }))!;
    }

    private async Task<AdminStatsDto> BuildAsync(ScopeSet scope, StatsPeriod period, string? serviceType,
        DateOnly today, CancellationToken ct)
    {
        var previous = AdminStatsRules.Previous(period);
        var current = Filter(scope, serviceType, period);
        var before = Filter(scope, serviceType, previous);
        var cards = await CardsAsync(current, before, ct);
        var format = AdminStatsRules.SqlBucketFormat(period);
        var collected = await repository.CollectedByBucketAsync(current, format, ct);
        var refunded = await repository.RefundedByBucketAsync(current, format, ct);
        var series = AdminStatsRules.Buckets(period).Select(bucket =>
        {
            var inBucket = collected.GetValueOrDefault(bucket);
            var outBucket = refunded.GetValueOrDefault(bucket);
            return new RevenuePointDto(bucket, inBucket, outBucket, AdminStatsRules.NetRevenue(inBucket, outBucket));
        }).ToList();
        var tours = serviceType is null or ServiceType.Tour;
        var (refundCount, refundAmount) = await refunds.PendingTotalsAsync(scope, ct);
        return new AdminStatsDto(period.From, period.To, previous.From, previous.To,
            AdminStatsRules.ByDay(period) ? "day" : "month", serviceType, cards, series,
            await repository.OrdersByStatusAsync(current, ct), await repository.CollectedByProviderAsync(current, ct),
            tours ? await repository.TopToursAsync(current, AdminStatsRules.TopTours, ct) : [],
            tours
                ? await repository.LowFillDeparturesAsync(scope, today, today.AddDays(AdminStatsRules.UpcomingDays),
                    AdminStatsRules.LowFillPercent, AdminStatsRules.MaxLowFillRows, ct)
                : [],
            new RefundQueueTotalsDto(refundCount, refundAmount), await underMinimum.ListAsync(scope, today, ct),
            await repository.OutstandingAsync(scope, serviceType, ct));
    }

    /// <summary>The figure cards of the stats page for a scope the caller already narrowed (the assistant tool).
    /// </summary>
    public Task<StatsCardsDto> CardsAsync(ScopeSet scope, StatsPeriod period, CancellationToken ct) =>
        CardsAsync(Filter(scope, null, period), Filter(scope, null, AdminStatsRules.Previous(period)), ct);

    private async Task<StatsCardsDto> CardsAsync(StatsFilter current, StatsFilter before, CancellationToken ct)
    {
        var revenueNow = AdminStatsRules.NetRevenue(await repository.CollectedAsync(current, ct),
            await repository.RefundedAsync(current, ct));
        var revenueBefore = AdminStatsRules.NetRevenue(await repository.CollectedAsync(before, ct),
            await repository.RefundedAsync(before, ct));
        var now = await repository.OrderTotalsAsync(current, ct);
        var then = await repository.OrderTotalsAsync(before, ct);
        return new StatsCardsDto(
            Figure(revenueNow, revenueBefore),
            Figure(now.Orders, then.Orders),
            Figure(now.Confirmed, then.Confirmed),
            Figure(AdminStatsRules.Share(now.Cancelled, now.Orders),
                AdminStatsRules.Share(then.Cancelled, then.Orders)),
            Figure(AdminStatsRules.Average(now.PaidTotal, now.PaidOrders),
                AdminStatsRules.Average(then.PaidTotal, then.PaidOrders)));
    }

    private static StatFigureDto Figure(decimal? value, decimal? previous) => new(value, previous,
        value is { } v && previous is { } p ? AdminStatsRules.Change(v, p) : null);

    private static StatsFilter Filter(ScopeSet scope, string? serviceType, StatsPeriod period) =>
        new(scope, serviceType, period.StartUtc, period.EndUtc);

    /// <summary>The scope is part of the key, so one branch's figures are never served to another.</summary>
    private static string CacheKey(ScopeSet scope, StatsPeriod period, string? serviceType, DateOnly today) =>
        string.Join(':', "admin-stats", scope.IsGlobal ? "all" : string.Join(',', scope.BranchIds.Order()),
            period.From, period.To, serviceType ?? "all", today);
}
