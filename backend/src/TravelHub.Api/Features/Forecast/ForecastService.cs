using System.Diagnostics;
using Microsoft.Extensions.Options;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Common.Http;
using TravelHub.Api.Common.Time;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Admin.Audit;
using TravelHub.Api.Features.Admin.Departures;
using TravelHub.Api.Features.Auth;
using TravelHub.Api.Features.RevenueManagement;

namespace TravelHub.Api.Features.Forecast;

/// <summary>
/// Runs the forecast for every departure on sale and serves it. Forecasting only warns: nothing here changes a
/// departure or an order, or sends anything; it writes departure_forecasts (and its audit line), then the fare plan
/// recomputes the protection levels of departure_fare_classes from the new forecast.
/// </summary>
/// <param name="farePlans">Null only where a test runs the forecast alone.</param>
public sealed class ForecastService(ForecastRepository repository, AdminDepartureRepository departures,
    AdminAccessService accessService, DemandForecaster forecaster, IOptions<ForecastOptions> options,
    VietnamClock clock, ILogger<ForecastService> logger, FarePlanService? farePlans = null)
{
    private const string NotFound = "Không tìm thấy lịch khởi hành.";

    /// <summary>"Tính lại" (admins only): the same run as the nightly job, written to the audit log.</summary>
    public async Task<ForecastRunDto> RecomputeAsync(Account account, CancellationToken ct)
    {
        var access = await accessService.RequireAdminAsync(account, ct);
        var audit = await accessService.AuditAsync(access, AuditActions.ForecastRecompute, AuditEntities.Forecast,
            "all", null, "Tính lại dự báo số khách cho các lịch đang bán", null, ct);
        return await RunAsync(audit, ct);
    }

    public async Task<ForecastRunDto> RunAsync(AuditEntry? audit, CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var today = clock.Today;
        var method = options.Value.EffectiveMethod;
        var targets = await repository.TargetsAsync(today, ct);
        var history = await repository.HistoryAsync(today, ct);
        var results = targets.Select(t => (t.DepartureId, forecaster.Forecast(t, history, method, today))).ToList();
        var at = clock.UtcNow;
        await repository.SaveAsync(results, at, history.Any(c => c.IsSimulated), audit, ct);
        if (farePlans is not null) await farePlans.RunAsync(ct);
        logger.LogInformation("Forecast run: {Count} departures, {Forecast} with a forecast, method {Method}, {Ms} ms",
            results.Count, results.Count(r => r.Item2.Predicted is not null), method, watch.ElapsedMilliseconds);
        return new ForecastRunDto(results.Count, at, method);
    }

    /// <summary>404 outside the operator's view, as for the departure itself.</summary>
    public async Task<DepartureForecastDetailDto> DetailAsync(Account account, string rawId, CancellationToken ct)
    {
        var access = await accessService.RequireAsync(account, ct);
        var id = ResourceId.Parse(rawId, "id");
        var row = await departures.FindAsync(id, ct);
        if (row is null || !access.View.Covers(row.BranchId)) throw ApiException.NotFound(NotFound);
        var d = row.Departure;
        return new DepartureForecastDetailDto(d.Id, d.TourCode, d.TourTitle, d.DepartureDate, d.Capacity, d.MinGuests,
            await repository.CurveAsync(id, ct), d.Forecast);
    }
}
