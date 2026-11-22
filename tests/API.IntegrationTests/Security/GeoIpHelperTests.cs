using System.Net;
using API.Helpers;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;

namespace API.IntegrationTests.Security;

/// <summary>
/// Unit tests proving CF/proxy country headers are trusted ONLY after Cloudflare origin
/// verification, the debug override is gated by config (prod off / dev on), and the
/// IP fallback uses the connection IP.
/// </summary>
public class GeoIpHelperTests
{
    private static HttpRequest BuildRequest(Action<HttpContext> configure)
    {
        var ctx = new DefaultHttpContext();
        configure(ctx);
        return ctx.Request;
    }

    [Fact]
    public void CfHeader_TrustedWhenOriginVerified()
    {
        var req = BuildRequest(c => c.Request.Headers["CF-IPCountry"] = "EG");
        GeoIpHelper
            .DetectCountryFromHeaders(req, new GeoIpOptions(), originVerified: true)
            .Should()
            .Be("EG");
    }

    [Fact]
    public void CfHeader_IgnoredWhenNotVerified_SpoofProtection()
    {
        var req = BuildRequest(c => c.Request.Headers["CF-IPCountry"] = "EG");
        GeoIpHelper
            .DetectCountryFromHeaders(req, new GeoIpOptions(), originVerified: false)
            .Should()
            .BeNull();
    }

    [Fact]
    public void ProxyHeader_TrustedOnlyWhenEnabledAndVerified()
    {
        var req = BuildRequest(c => c.Request.Headers["X-Country-Code"] = "SA");

        GeoIpHelper
            .DetectCountryFromHeaders(req, new GeoIpOptions { TrustProxyHeaders = false }, true)
            .Should()
            .BeNull();
        GeoIpHelper
            .DetectCountryFromHeaders(req, new GeoIpOptions { TrustProxyHeaders = true }, true)
            .Should()
            .Be("SA");
        GeoIpHelper
            .DetectCountryFromHeaders(req, new GeoIpOptions { TrustProxyHeaders = true }, false)
            .Should()
            .BeNull();
    }

    [Fact]
    public void DebugOverride_HonoredOnlyWhenAllowed()
    {
        var req = BuildRequest(c =>
            c.Request.Query = new QueryCollection(
                new Dictionary<string, StringValues> { ["debugCountry"] = "eg" }
            )
        );

        // Dev/QA: enabled ⇒ used (even without origin verification).
        GeoIpHelper
            .DetectCountryFromHeaders(
                req,
                new GeoIpOptions { AllowDebugCountryOverride = true },
                false
            )
            .Should()
            .Be("EG");

        // Production: disabled ⇒ ignored entirely.
        GeoIpHelper
            .DetectCountryFromHeaders(
                req,
                new GeoIpOptions { AllowDebugCountryOverride = false },
                false
            )
            .Should()
            .BeNull();
    }

    [Fact]
    public void InvalidCountryCodes_Rejected()
    {
        var req = BuildRequest(c => c.Request.Headers["CF-IPCountry"] = "XX"); // CF "unknown"
        GeoIpHelper
            .DetectCountryFromHeaders(req, new GeoIpOptions(), originVerified: true)
            .Should()
            .BeNull();
    }

    [Fact]
    public void GetClientIp_ReturnsConnectionRemoteIp()
    {
        var req = BuildRequest(c => c.Connection.RemoteIpAddress = IPAddress.Parse("203.0.113.5"));
        GeoIpHelper.GetClientIp(req).Should().Be("203.0.113.5");
    }
}
