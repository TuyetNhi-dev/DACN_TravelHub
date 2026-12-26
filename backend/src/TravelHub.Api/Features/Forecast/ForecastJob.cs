using Microsoft.Extensions.Options;
using TravelHub.Api.Common.Time;

namespace TravelHub.Api.Features.Forecast;

/// <summary>Forecast:* settings (appsettings or user-secrets).</summary>
public sealed class ForecastOptions
{
    public const string Section = "Forecast";

    /// <summary>The method of the latest evaluation (docs/forecast-evaluation.md): pickup.</summary>
    public string Method { get; set; } = ForecastMethods.Pickup;

    /// <summary>Hour of the nightly run, Vietnam time.</summary>
    public int RunAtHour { get; set; } = 2;

    public bool Enabled { get; set; } = true;

    public string EffectiveMethod => ForecastMethods.All.Contains(Method) ? Method : ForecastMethods.Pickup;
}

public static class ForecastSchedule
{
    /// <summary>A forecast older than this is stale at start-up (the app was off during the night).</summary>
    public static readonly TimeSpan StaleAfter = TimeSpan.FromHours(24);

    public static DateTime NextRun(DateTime nowUtc, int vietnamHour)
    {
        var local = VietnamClock.ToVietnamTime(nowUtc);
        var run = local.Date.AddHours(vietnamHour);
        if (run <= local) run = run.AddDays(1);
        return nowUtc + (run - local);
    }

    public static bool RunsAtStart(DateTime? latestUtc, DateTime nowUtc) =>
        latestUtc is not { } latest || nowUtc - latest >= StaleAfter;
}

/// <summary>Recomputes every forecast each night (and once at start when the last run is stale). It only writes
/// departure_forecasts; nothing else is changed or sent.</summary>
public sealed class ForecastJob(IServiceScopeFactory scopes, IOptions<ForecastOptions> options, VietnamClock clock,
    ILogger<ForecastJob> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled) return;
        if (await LatestAsync(stoppingToken) is var latest && ForecastSchedule.RunsAtStart(latest, clock.UtcNow))
            await RunAsync(stoppingToken);
        while (!stoppingToken.IsCancellationRequested)
        {
            var wait = ForecastSchedule.NextRun(clock.UtcNow, options.Value.RunAtHour) - clock.UtcNow;
            try
            {
                await Task.Delay(wait, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            await RunAsync(stoppingToken);
        }
    }

    private async Task<DateTime?> LatestAsync(CancellationToken ct)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<ForecastRepository>().LatestComputedAtAsync(ct);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            logger.LogError(error, "Could not read the last forecast run; running now");
            return null;
        }
    }

    private async Task RunAsync(CancellationToken ct)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<ForecastService>().RunAsync(null, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Shutting down.
        }
        catch (Exception error)
        {
            logger.LogError(error, "Forecast run failed; trying again at the next scheduled hour");
        }
    }
}
