namespace TravelHub.Api.Features.Flights;

public sealed class DuffelSandboxOptions
{
    public const string SectionName = "Duffel";
    public string? TestAccessToken { get; init; }

    public bool IsConfigured => TestAccessToken?.StartsWith("duffel_test_", StringComparison.Ordinal) == true;
}
