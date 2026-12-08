using Microsoft.AspNetCore.Http;
using TravelHub.Api.Configuration;

namespace TravelHub.Api.Tests;

/// <summary>The safe header set on API answers; the live check (curl -I) is in the security review notes.</summary>
public sealed class SecurityHeadersTests
{
    [Fact]
    public void Api_answers_get_the_safe_headers_and_no_full_csp()
    {
        var headers = new DefaultHttpContext().Response.Headers;

        SecurityHeaders.Apply(headers);

        Assert.Equal("frame-ancestors 'none'", headers.ContentSecurityPolicy.ToString());
        Assert.Equal("DENY", headers.XFrameOptions.ToString());
        Assert.Equal("nosniff", headers.XContentTypeOptions.ToString());
        Assert.Equal("strict-origin-when-cross-origin", headers["Referrer-Policy"].ToString());
        // Camera for the site itself only: staff scan ticket QR codes at check-in.
        Assert.Equal("camera=(self), microphone=(), geolocation=()", headers["Permissions-Policy"].ToString());
    }

    [Fact]
    public void Applying_twice_keeps_one_value_per_header()
    {
        var headers = new DefaultHttpContext().Response.Headers;
        SecurityHeaders.Apply(headers);
        SecurityHeaders.Apply(headers);
        Assert.Single(headers.XContentTypeOptions);
    }
}

/// <summary>The public health check says the database answers, without naming it outside Development.</summary>
public sealed class HealthReportTests
{
    [Fact]
    public void The_database_name_is_shown_only_in_development()
    {
        Assert.Equal("saihanh_db", Features.Health.HealthEndpoints.Report("saihanh_db", isDevelopment: true).Database);
        var production = Features.Health.HealthEndpoints.Report("saihanh_db", isDevelopment: false);
        Assert.Equal(("ok", null), (production.Status, production.Database));
    }
}
