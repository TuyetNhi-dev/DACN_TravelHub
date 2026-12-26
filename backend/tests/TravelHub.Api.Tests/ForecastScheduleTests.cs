using TravelHub.Api.Features.Forecast;

namespace TravelHub.Api.Tests;

/// <summary>The nightly forecast job: next run at the configured Vietnam hour, and a catch-up run at start when the
/// last forecast is stale.</summary>
public sealed class ForecastScheduleTests
{
    [Fact]
    public void The_next_run_is_the_next_time_it_is_the_run_hour_in_vietnam()
    {
        // 01:00 UTC = 08:00 in Vietnam: next 02:00 Vietnam is tomorrow 19:00 UTC today.
        var morning = new DateTime(2026, 12, 26, 1, 0, 0, DateTimeKind.Utc);
        Assert.Equal(new DateTime(2026, 12, 26, 19, 0, 0, DateTimeKind.Utc), ForecastSchedule.NextRun(morning, 2));
        // 18:30 UTC = 01:30 Vietnam: half an hour to go.
        var night = new DateTime(2026, 12, 26, 18, 30, 0, DateTimeKind.Utc);
        Assert.Equal(new DateTime(2026, 12, 26, 19, 0, 0, DateTimeKind.Utc), ForecastSchedule.NextRun(night, 2));
    }

    [Fact]
    public void A_missing_or_day_old_forecast_runs_at_start()
    {
        var now = new DateTime(2026, 12, 26, 3, 0, 0, DateTimeKind.Utc);
        Assert.True(ForecastSchedule.RunsAtStart(null, now));
        Assert.True(ForecastSchedule.RunsAtStart(now.AddHours(-25), now));
        Assert.False(ForecastSchedule.RunsAtStart(now.AddHours(-3), now));
    }

    [Fact]
    public void An_unknown_configured_method_falls_back_to_pickup()
    {
        Assert.Equal(ForecastMethods.Seasonal, new ForecastOptions { Method = "seasonal" }.EffectiveMethod);
        Assert.Equal(ForecastMethods.Pickup, new ForecastOptions { Method = "magic" }.EffectiveMethod);
        Assert.Equal(ForecastMethods.Pickup, new ForecastOptions().EffectiveMethod);
    }
}
