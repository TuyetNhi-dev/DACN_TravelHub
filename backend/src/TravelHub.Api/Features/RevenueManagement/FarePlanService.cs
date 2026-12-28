using Microsoft.Extensions.Options;
using TravelHub.Api.Common.Time;

namespace TravelHub.Api.Features.RevenueManagement;

/// <summary>
/// The nightly re-optimisation, run right after the forecast (job and "Tính lại dự báo"): gives new departures their
/// classes, then recomputes each on-sale departure's protection levels from its newest forecast. It runs whether or
/// not seats are sold by class, so admins always see the suggestion; departures past their sales cut-off are not
/// on sale and keep their last plan.
/// </summary>
public sealed class FarePlanService(FareClassRepository repository, IOptions<RevenueManagementOptions> options,
    VietnamClock clock, ILogger<FarePlanService> logger)
{
    public async Task<int> RunAsync(CancellationToken ct)
    {
        var today = clock.Today;
        var settings = options.Value;
        var added = await repository.EnsureClassesAsync(settings.Classes, today, ct);
        var inputs = await repository.PlanInputsAsync(today, ct);
        var plans = inputs.SelectMany(input => FarePlanner.Plan(input.Classes, input.Outlook, input.Sold,
                input.SeatsLeft, input.DepartureDate, today, settings.ShareOf)
            .Select(plan => (input.DepartureId, plan))).ToList();
        await repository.SavePlansAsync(plans, clock.UtcNow, ct);
        logger.LogInformation("Fare plan: {Departures} departures planned, {Added} given classes", inputs.Count, added);
        return inputs.Count;
    }
}
