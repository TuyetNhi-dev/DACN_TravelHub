using Microsoft.AspNetCore.Http;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Configuration;
using TravelHub.Api.Features.Bookings;

namespace TravelHub.Api.Tests;

/// <summary>Simulated payment confirms an order for free, so it must be off unless the server turns it on.</summary>
public sealed class SimulatedPaymentFlagTests
{
    [Fact]
    public void Off_by_default()
    {
        Assert.False(new BookingOptions().SimulatedPaymentEnabled);
    }

    [Fact]
    public void Disabled_flag_refuses_with_403()
    {
        var error = Assert.Throws<ApiException>(() =>
            BookingPaymentService.EnsureSimulatedPaymentEnabled(new BookingOptions()));

        Assert.Equal(StatusCodes.Status403Forbidden, error.StatusCode);
        Assert.Equal(BookingPaymentService.SimulatedPaymentDisabledCode, error.Code);
    }

    [Fact]
    public void Enabled_flag_allows_payment()
    {
        BookingPaymentService.EnsureSimulatedPaymentEnabled(new BookingOptions { SimulatedPaymentEnabled = true });
    }

    [Fact]
    public void Only_development_settings_turn_it_on()
    {
        var production = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "appsettings.json"));
        var development = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "appsettings.Development.json"));

        Assert.DoesNotContain("SimulatedPaymentEnabled", production);
        Assert.Contains("\"SimulatedPaymentEnabled\": true", development);
    }
}
