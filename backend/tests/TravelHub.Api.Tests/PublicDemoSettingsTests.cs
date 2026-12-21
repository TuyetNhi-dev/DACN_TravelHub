using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using TravelHub.Api.Configuration;
using TravelHub.Api.Features.Assistant;

namespace TravelHub.Api.Tests;

/// <summary>
/// Settings the public demo (scripts/demo/public-demo.sh) turns on through environment variables. Without them the
/// local machine must behave exactly as before.
/// </summary>
public sealed class PublicDemoSettingsTests
{
    private static ServiceProvider Build(Dictionary<string, string?> settings)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Development,
            ApplicationName = typeof(ServiceRegistration).Assembly.GetName().Name,
        });
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection(settings);
        builder.Services.AddTravelHubServices(builder.Configuration);
        builder.Services.AddTravelHubSecurity(builder.Environment);
        return builder.Services.BuildServiceProvider();
    }

    [Fact]
    public void Forwarded_proto_is_trusted_only_when_the_flag_is_set()
    {
        using var local = Build([]);
        var plain = local.GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value;
        Assert.Equal(ForwardedHeaders.XForwardedFor, plain.ForwardedHeaders);

        using var tunnel = Build(new() { [SecurityRegistration.TrustForwardedProtoKey] = "true" });
        var trusted = tunnel.GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value;
        Assert.Equal(ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto, trusted.ForwardedHeaders);
        // Still only the Next.js server on this machine is believed, and only one hop.
        Assert.Equal(1, trusted.ForwardLimit);
        Assert.All(trusted.KnownProxies, ip => Assert.True(System.Net.IPAddress.IsLoopback(ip)));
        Assert.Empty(trusted.KnownIPNetworks);
    }

    [Fact]
    public void Without_settings_there_is_no_site_wide_assistant_cap()
    {
        using var local = Build([]);
        Assert.Null(local.GetRequiredService<IOptions<RateLimiterOptions>>().Value.GlobalLimiter);

        using var tunnel = Build(new() { ["Ai:GlobalChatsPerMinute"] = "10" });
        Assert.NotNull(tunnel.GetRequiredService<IOptions<RateLimiterOptions>>().Value.GlobalLimiter);
    }

    [Theory]
    [InlineData(null, AiOptions.DefaultChatsPerMinute)]
    [InlineData("3", 3)]
    [InlineData("0", AiOptions.DefaultChatsPerMinute)]
    public void Chats_per_user_come_from_settings(string? configured, int expected)
    {
        var settings = configured is null ? new Dictionary<string, string?>()
            : new Dictionary<string, string?> { ["Ai:ChatsPerMinute"] = configured };
        using var provider = Build(settings);
        Assert.Equal(expected, provider.GetRequiredService<IOptions<AiOptions>>().Value.EffectiveChatsPerMinute);
    }

    [Fact]
    public void The_site_wide_cap_counts_only_assistant_chats()
    {
        static HttpContext At(string? policy)
        {
            var context = new DefaultHttpContext();
            var metadata = policy is null ? new EndpointMetadataCollection()
                : new EndpointMetadataCollection(new EnableRateLimitingAttribute(policy));
            context.SetEndpoint(new Endpoint(null, metadata, "test"));
            return context;
        }
        var chat = SecurityRegistration.AssistantSitePartition(At(AssistantEndpoints.RateLimitPolicy), 2);
        using var limiter = chat.Factory(chat.PartitionKey);
        Assert.True(limiter.AttemptAcquire().IsAcquired);
        Assert.True(limiter.AttemptAcquire().IsAcquired);
        Assert.False(limiter.AttemptAcquire().IsAcquired);

        var other = SecurityRegistration.AssistantSitePartition(At(null), 2);
        Assert.NotEqual(chat.PartitionKey, other.PartitionKey);
        using var free = other.Factory(other.PartitionKey);
        for (var i = 0; i < 10; i++) Assert.True(free.AttemptAcquire().IsAcquired);
    }
}
