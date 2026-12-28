using Microsoft.Extensions.Options;
using TravelHub.Api.Common.Time;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Admin.Bookings;
using TravelHub.Api.Features.Admin.Departures;
using TravelHub.Api.Features.Auth;
using TravelHub.Api.Features.RevenueManagement;

namespace TravelHub.Api.Features.Admin.Dashboard;

/// <param name="revenue">With <paramref name="fareClasses"/>, null where a test builds the service by hand.</param>
public sealed class DashboardService(AdminAccessService accessService, DashboardRepository repository,
    RefundQueueRepository refunds, UnderMinimumRepository underMinimum, VietnamClock clock,
    IOptions<RevenueManagementOptions>? revenue = null, FareClassRepository? fareClasses = null)
{
    public async Task<DashboardDto> GetAsync(Account account, string? scopeValue, CancellationToken ct)
    {
        var (_, scope) = await accessService.SelectAsync(account, scopeValue, ct);
        var today = clock.Today;
        var (dayStart, dayEnd) = DashboardRules.DayUtc(today);
        var branches = await accessService.BranchesAsync(ct);
        var series = await SeriesAsync(scope, today, branches, ct);
        var thisMonth = series[^1].Regions.Sum(r => r.Revenue);
        var lastMonth = series[^2].Regions.Sum(r => r.Revenue);
        var upcoming = await repository.UpcomingAsync(scope, today, ct);
        var belowMinimum = await underMinimum.ListAsync(scope, today, ct);
        var seats = await repository.SeatTotalsAsync(scope, today, today.AddDays(DashboardRules.OccupancyDays), ct);
        var todo = new DashboardTodoDto(
            await repository.OverduePendingItemsAsync(scope,
                clock.UtcNow.AddHours(-DashboardRules.PendingOverdueHours), ct),
            await repository.NewServiceRequestsAsync(ct),
            belowMinimum.Count, await refunds.CountPendingAsync(scope, ct));
        return new DashboardDto(
            await repository.OrdersCreatedAsync(scope, dayStart, dayEnd, ct), thisMonth, lastMonth,
            DashboardRules.ChangePercent(thisMonth, lastMonth), await repository.PendingItemsAsync(scope, ct),
            DashboardRules.OccupancyPercent(seats), upcoming, series[^1].Regions, series, todo, belowMinimum,
            await FareClassesAsync(scope, today, ct));
    }

    private async Task<FareClassSummaryDto?> FareClassesAsync(ScopeSet scope, DateOnly today, CancellationToken ct)
    {
        if (revenue?.Value is not { FareClassesEnabled: true } settings || fareClasses is null) return null;
        var departures = await fareClasses.OnSaleAsync(scope, today, null, ct);
        var classes = await fareClasses.ListAsync(departures.Select(d => d.Id).ToList(), ct);
        var protecting = departures.Count(d => classes.TryGetValue(d.Id, out var list)
            && FareClassRules.IsProtecting(list, d.SeatsLeft, d.DepartureDate, today));
        var (start, end) = DashboardRules.MonthUtc(new DateOnly(today.Year, today.Month, 1));
        var byClass = await fareClasses.RevenueByClassAsync(scope, start, end, ct);
        var codes = settings.Classes.Select(c => c.Code).Concat(byClass.Keys).Distinct();
        return new FareClassSummaryDto(protecting, codes.Select(code =>
            new ClassRevenueDto(code, settings.NameOf(code), byClass.GetValueOrDefault(code))).ToList());
    }

    /// <summary>Revenue per region for each of the last six months, oldest first (this month last).</summary>
    private async Task<IReadOnlyList<MonthRevenueDto>> SeriesAsync(ScopeSet scope, DateOnly today,
        IReadOnlyList<BranchRef> branches, CancellationToken ct)
    {
        var months = new List<MonthRevenueDto>();
        foreach (var first in DashboardRules.LastMonths(today, DashboardRules.SeriesMonths))
        {
            var (start, end) = DashboardRules.MonthUtc(first);
            var revenue = await repository.RevenueByRegionAsync(scope, start, end, ct);
            months.Add(new MonthRevenueDto(DashboardRules.MonthKey(first),
                DashboardRules.RegionRows(revenue, branches, scope)));
        }
        return months;
    }
}
