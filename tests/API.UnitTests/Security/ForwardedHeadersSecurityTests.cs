using System.Net;
using System.Threading.RateLimiting;
using API.Extensions;
using AstraFlow.Assertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace API.UnitTests.Security;

/// <summary>
/// Security regression tests for Forwarded Headers Trust Boundary and Rate Limiting.
/// Verifies:
/// 1. Untrusted X-Forwarded-For cannot spoof client identity.
/// 2. Untrusted forwarded headers cannot bypass login throttling.
/// 3. Configured trusted proxies and CIDR networks (.NET 10 System.Net.IPNetwork) are handled correctly.
/// 4. Unconfigured production proxy trust fails safely (fail-closed, never trusts all proxies).
/// 5. Native local development works without a reverse proxy.
/// </summary>
public sealed class ForwardedHeadersSecurityTests
{
    private static ForwardedHeadersMiddleware CreateMiddleware(
        ForwardedHeadersSettings settings,
        RequestDelegate? next = null
    )
    {
        var options = new ForwardedHeadersOptions();
        ForwardedHeadersConfiguration.ConfigureForwardedHeadersOptions(options, settings);
        return new ForwardedHeadersMiddleware(
            next ?? (_ => Task.CompletedTask),
            NullLoggerFactory.Instance,
            Options.Create(options)
        );
    }

    // ─────────────────────────────────────────────────────────────────────────────
    // 1. Untrusted X-Forwarded-For cannot spoof client identity
    // ─────────────────────────────────────────────────────────────────────────────
    [Fact]
    public async Task UntrustedForwardedFor_FromDirectClient_CannotSpoofRemoteIp()
    {
        // Direct internet client connection (untrusted IP)
        var actualClientIp = IPAddress.Parse("198.51.100.55");
        var spoofedIp = "203.0.113.195";

        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = actualClientIp;
        context.Request.Headers["X-Forwarded-For"] = spoofedIp;

        // Default unconfigured settings (no proxies trusted)
        var settings = new ForwardedHeadersSettings();
        var middleware = CreateMiddleware(settings);

        await middleware.Invoke(context);

        // RemoteIpAddress MUST NOT be modified by untrusted forwarded headers
        context.Connection.RemoteIpAddress.Should().Be(actualClientIp);
    }

    // ─────────────────────────────────────────────────────────────────────────────
    // 2. Untrusted forwarded headers cannot bypass login throttling
    // ─────────────────────────────────────────────────────────────────────────────
    [Fact]
    public async Task UntrustedForwardedHeaders_RotatingSpoofedIps_CannotBypassLoginPartitionKey()
    {
        var actualAttackerIp = IPAddress.Parse("198.51.100.99");
        var settings = new ForwardedHeadersSettings();
        var middleware = CreateMiddleware(settings);

        // Attacker attempts 15 logins rotating X-Forwarded-For on each attempt
        for (int i = 1; i <= 15; i++)
        {
            var context = new DefaultHttpContext();
            context.Connection.RemoteIpAddress = actualAttackerIp;
            context.Request.Headers["X-Forwarded-For"] = $"10.0.{i / 256}.{i % 256}";

            await middleware.Invoke(context);

            // RemoteIpAddress MUST stay the physical attacker IP
            context.Connection.RemoteIpAddress.Should().Be(actualAttackerIp);

            // The login rate limiter partition key uses RemoteIpAddress
            var partitionKey =
                $"login:{context.Connection.RemoteIpAddress?.ToString() ?? "unknown"}";
            partitionKey.Should().Be("login:198.51.100.99");
        }
    }

    [Fact]
    public async Task UntrustedForwardedHeaders_RotatingSpoofedIps_CannotBypassActualRateLimiterLease()
    {
        var actualAttackerIp = IPAddress.Parse("198.51.100.99");
        var settings = new ForwardedHeadersSettings();
        var middleware = CreateMiddleware(settings);

        // Standard Login rate limiter configured with limit of 10 per 5 min window
        var limiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
        {
            var clientIp = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            return RateLimitPartition.GetFixedWindowLimiter(
                $"login:{clientIp}",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 10,
                    Window = TimeSpan.FromMinutes(5),
                    QueueLimit = 0,
                }
            );
        });

        // Attacker attempts 15 logins rotating X-Forwarded-For on each attempt
        for (int i = 1; i <= 15; i++)
        {
            var context = new DefaultHttpContext();
            context.Connection.RemoteIpAddress = actualAttackerIp;
            context.Request.Headers["X-Forwarded-For"] = $"10.0.{i / 256}.{i % 256}";

            await middleware.Invoke(context);

            using var lease = limiter.AttemptAcquire(context);

            if (i <= 10)
            {
                // First 10 requests from this physical IP are permitted
                lease.IsAcquired.Should().BeTrue();
            }
            else
            {
                // Requests 11-15 MUST be throttled despite rotating X-Forwarded-For headers
                lease.IsAcquired.Should().BeFalse();
            }
        }
    }

    [Fact]
    public async Task InsecureClearedConfig_VulnerabilityDemonstration_AllowsRateLimitBypass()
    {
        var actualAttackerIp = IPAddress.Parse("198.51.100.99");

        // Simulate the old vulnerable configuration that unconditionally cleared KnownIPNetworks and KnownProxies
        var insecureOptions = new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
        };
        insecureOptions.KnownIPNetworks.Clear();
        insecureOptions.KnownProxies.Clear(); // In ASP.NET Core, empty means "trust ALL callers"

        var vulnerableMiddleware = new ForwardedHeadersMiddleware(
            _ => Task.CompletedTask,
            NullLoggerFactory.Instance,
            Options.Create(insecureOptions)
        );

        var limiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
        {
            var clientIp = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            return RateLimitPartition.GetFixedWindowLimiter(
                $"login:{clientIp}",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 10,
                    Window = TimeSpan.FromMinutes(5),
                    QueueLimit = 0,
                }
            );
        });

        // In the vulnerable state, all 15 requests succeed because X-Forwarded-For rewrites RemoteIpAddress to a new IP each time
        for (int i = 1; i <= 15; i++)
        {
            var context = new DefaultHttpContext();
            context.Connection.RemoteIpAddress = actualAttackerIp;
            context.Request.Headers["X-Forwarded-For"] = $"10.0.0.{i}";

            await vulnerableMiddleware.Invoke(context);

            using var lease = limiter.AttemptAcquire(context);
            // This proves the vulnerability: all 15 requests bypass rate limiting under the old insecure config!
            lease.IsAcquired.Should().BeTrue();
        }
    }

    [Fact]
    public async Task TrustedProxy_ForwardedClients_AreNotThrottledTogetherUnderProxyIp()
    {
        var trustedProxyIp = IPAddress.Parse("10.0.0.1");
        var settings = new ForwardedHeadersSettings
        {
            KnownProxies = new List<string> { "10.0.0.1" },
            ForwardLimit = 1,
        };
        var middleware = CreateMiddleware(settings);

        var limiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
        {
            var clientIp = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            return RateLimitPartition.GetFixedWindowLimiter(
                $"login:{clientIp}",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 10,
                    Window = TimeSpan.FromMinutes(5),
                    QueueLimit = 0,
                }
            );
        });

        // 12 distinct genuine clients connecting through the trusted reverse proxy
        for (int i = 1; i <= 12; i++)
        {
            var context = new DefaultHttpContext();
            context.Connection.RemoteIpAddress = trustedProxyIp;
            context.Request.Headers["X-Forwarded-For"] = $"198.51.100.{i}";

            await middleware.Invoke(context);

            // Because the proxy is trusted, each client IP is accurately extracted
            context.Connection.RemoteIpAddress.Should().Be(IPAddress.Parse($"198.51.100.{i}"));

            using var lease = limiter.AttemptAcquire(context);
            // Each client gets their own rate limit partition, so all 12 distinct users succeed
            lease.IsAcquired.Should().BeTrue();
        }
    }

    // ─────────────────────────────────────────────────────────────────────────────
    // 3. Configured trusted proxies and networks are handled correctly
    // ─────────────────────────────────────────────────────────────────────────────
    [Fact]
    public async Task ConfiguredTrustedProxy_SingleIp_RewritesClientIpCorrectly()
    {
        var trustedProxyIp = IPAddress.Parse("10.0.0.1");
        var realClientIp = IPAddress.Parse("203.0.113.42");

        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = trustedProxyIp;
        context.Request.Headers["X-Forwarded-For"] = realClientIp.ToString();

        var settings = new ForwardedHeadersSettings
        {
            KnownProxies = new List<string> { "10.0.0.1" },
            ForwardLimit = 1,
        };
        var middleware = CreateMiddleware(settings);

        await middleware.Invoke(context);

        // When connection comes from configured trusted proxy, X-Forwarded-For is trusted
        context.Connection.RemoteIpAddress.Should().Be(realClientIp);
    }

    [Fact]
    public async Task ConfiguredTrustedNetwork_CidrBlock_RewritesClientIpCorrectly()
    {
        // Proxy inside 172.16.0.0/12 VPC
        var proxyInVpc = IPAddress.Parse("172.20.10.5");
        var realClientIp = IPAddress.Parse("198.51.100.88");

        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = proxyInVpc;
        context.Request.Headers["X-Forwarded-For"] = realClientIp.ToString();
        context.Request.Headers["X-Forwarded-Proto"] = "https";

        var settings = new ForwardedHeadersSettings
        {
            KnownNetworks = new List<string> { "172.16.0.0/12" },
            ForwardLimit = 1,
        };
        var middleware = CreateMiddleware(settings);

        await middleware.Invoke(context);

        context.Connection.RemoteIpAddress.Should().Be(realClientIp);
        context.Request.Scheme.Should().Be("https");
    }

    // ─────────────────────────────────────────────────────────────────────────────
    // 4. Unconfigured production proxy trust fails safely or ignores untrusted headers
    // ─────────────────────────────────────────────────────────────────────────────
    [Fact]
    public void UnconfiguredSettings_GuardsAgainstEmptyCollectionFailOpen()
    {
        var options = new ForwardedHeadersOptions();
        var settings = new ForwardedHeadersSettings
        {
            KnownProxies = new List<string>(),
            KnownNetworks = new List<string>(),
            TrustLoopback = false,
        };

        ForwardedHeadersConfiguration.ConfigureForwardedHeadersOptions(options, settings);

        // In ASP.NET Core, if both KnownProxies and KnownIPNetworks are empty,
        // it fails open and trusts ALL proxies.
        // Our security guard MUST ensure KnownProxies is not empty by inserting IPAddress.None.
        (options.KnownProxies.Count + options.KnownIPNetworks.Count)
            .Should()
            .BeGreaterThan(0);
        options.KnownProxies.Should().Contain(IPAddress.None);
    }

    [Fact]
    public async Task UnconfiguredProduction_DirectRequestWithForwardedProto_DoesNotOverrideScheme()
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse("198.51.100.7");
        context.Request.Scheme = "http";
        context.Request.Headers["X-Forwarded-Proto"] = "https";
        context.Request.Headers["X-Forwarded-For"] = "1.2.3.4";

        var settings = new ForwardedHeadersSettings(); // Unconfigured
        var middleware = CreateMiddleware(settings);

        await middleware.Invoke(context);

        context.Connection.RemoteIpAddress.Should().Be(IPAddress.Parse("198.51.100.7"));
        context.Request.Scheme.Should().Be("http");
    }

    // ─────────────────────────────────────────────────────────────────────────────
    // 5. Native local development works without a reverse proxy
    // ─────────────────────────────────────────────────────────────────────────────
    [Fact]
    public async Task NativeLocalDevelopment_DirectLoopbackClient_IdentifiedTruthfully()
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Loopback; // 127.0.0.1

        var settings = new ForwardedHeadersSettings(); // Default local dev settings
        var middleware = CreateMiddleware(settings);

        await middleware.Invoke(context);

        context.Connection.RemoteIpAddress.Should().Be(IPAddress.Loopback);
    }

    [Fact]
    public async Task NativeLocalDevelopment_LocalClientSendingForgedForwardedFor_IsIgnored()
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Loopback;
        context.Request.Headers["X-Forwarded-For"] = "10.200.100.50";

        // Without explicit TrustLoopback=true, local connections cannot forge X-Forwarded-For
        var settings = new ForwardedHeadersSettings { TrustLoopback = false };
        var middleware = CreateMiddleware(settings);

        await middleware.Invoke(context);

        // Forged header is rejected; remote IP remains loopback
        context.Connection.RemoteIpAddress.Should().Be(IPAddress.Loopback);
    }

    [Fact]
    public async Task NativeLocalDevelopment_WhenTrustLoopbackExplicitlyEnabled_AcceptsLocalProxy()
    {
        var realClientIp = IPAddress.Parse("198.51.100.12");
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Loopback;
        context.Request.Headers["X-Forwarded-For"] = realClientIp.ToString();

        // Local dev behind a local reverse proxy (e.g. local nginx or envoy on 127.0.0.1)
        var settings = new ForwardedHeadersSettings { TrustLoopback = true };
        var middleware = CreateMiddleware(settings);

        await middleware.Invoke(context);

        // When TrustLoopback is explicitly configured, loopback is trusted as a reverse proxy
        context.Connection.RemoteIpAddress.Should().Be(realClientIp);
    }

    // ─────────────────────────────────────────────────────────────────────────────
    // 6. ForwardLimit and Disabled Mode Verification
    // ─────────────────────────────────────────────────────────────────────────────
    [Fact]
    public void ForwardLimit_IsClampedToAtLeastOne()
    {
        var options = new ForwardedHeadersOptions();
        var settings = new ForwardedHeadersSettings
        {
            ForwardLimit = 0, // Invalid value
        };

        ForwardedHeadersConfiguration.ConfigureForwardedHeadersOptions(options, settings);

        options.ForwardLimit.Should().Be(1);
    }

    [Fact]
    public void DisabledSettings_DisablesForwardedHeadersProcessing()
    {
        var options = new ForwardedHeadersOptions();
        var settings = new ForwardedHeadersSettings { Enabled = false };

        ForwardedHeadersConfiguration.ConfigureForwardedHeadersOptions(options, settings);

        options.ForwardedHeaders.Should().Be(ForwardedHeaders.None);
    }

    [Fact]
    public async Task TrustedProxy_MultiHopChain_RespectsConfiguredForwardLimit()
    {
        // Topology: Real Client (203.0.113.195) -> Edge Proxy 1 (10.0.0.2) -> Internal Proxy 2 (10.0.0.1) -> Kestrel
        var edgeProxy1 = "10.0.0.2";
        var internalProxy2 = IPAddress.Parse("10.0.0.1");
        var realClientIp = IPAddress.Parse("203.0.113.195");

        // Case A: ForwardLimit = 1 (default) -> only immediate hop is unwrapped
        var settingsHop1 = new ForwardedHeadersSettings
        {
            KnownProxies = new List<string> { "10.0.0.1", "10.0.0.2" },
            ForwardLimit = 1,
        };
        var middlewareHop1 = CreateMiddleware(settingsHop1);

        var context1 = new DefaultHttpContext();
        context1.Connection.RemoteIpAddress = internalProxy2;
        context1.Request.Headers["X-Forwarded-For"] = $"{realClientIp}, {edgeProxy1}";

        await middlewareHop1.Invoke(context1);

        // ForwardLimit = 1 stops after unwrapping internalProxy2 -> client IP is edgeProxy1
        context1.Connection.RemoteIpAddress.Should().Be(IPAddress.Parse(edgeProxy1));

        // Case B: ForwardLimit = 2 -> unwraps both hops to reach real client IP
        var settingsHop2 = new ForwardedHeadersSettings
        {
            KnownProxies = new List<string> { "10.0.0.1", "10.0.0.2" },
            ForwardLimit = 2,
        };
        var middlewareHop2 = CreateMiddleware(settingsHop2);

        var context2 = new DefaultHttpContext();
        context2.Connection.RemoteIpAddress = internalProxy2;
        context2.Request.Headers["X-Forwarded-For"] = $"{realClientIp}, {edgeProxy1}";

        await middlewareHop2.Invoke(context2);

        // ForwardLimit = 2 unwraps both hops -> client IP is realClientIp
        context2.Connection.RemoteIpAddress.Should().Be(realClientIp);
    }

    [Fact]
    public void MalformedOrInvalidCidrAndIp_FailsClosedSafelyWithoutThrowing()
    {
        var options = new ForwardedHeadersOptions();
        var settings = new ForwardedHeadersSettings
        {
            KnownProxies = new List<string> { "not-an-ip", "999.999.999.999", "" },
            KnownNetworks = new List<string> { "invalid-cidr", "10.0.0.0/99", "" },
            TrustLoopback = false,
        };

        // Must not throw, and must treat invalid entries as having no valid trust configured
        var act = () =>
            ForwardedHeadersConfiguration.ConfigureForwardedHeadersOptions(options, settings);
        act.Should().NotThrow();

        // Since no valid proxies/networks were parsed, fail-closed sentinel must be added
        options.KnownProxies.Should().Contain(IPAddress.None);
        options.KnownIPNetworks.Should().BeEmpty();
    }

    [Theory]
    [InlineData("10.0.1.25")]
    [InlineData("172.18.0.4")]
    [InlineData("192.168.10.2")]
    [InlineData("100.64.0.12")] // Railway CGNAT internal proxy range
    public async Task TrustPrivateProxyNetworks_AcceptsRfc1918AndCgnatCloudflareChain_AndRejectsPublicSpoof(
        string internalProxyIp
    )
    {
        var realClientIp = IPAddress.Parse("198.51.100.42");
        var secondPrivateProxyHop = "10.0.0.2";

        var settings = new ForwardedHeadersSettings
        {
            Enabled = true,
            ForwardLimit = 2,
            TrustPrivateProxyNetworks = true,
        };
        var middleware = CreateMiddleware(settings);

        // Connection from private/CGNAT proxy with ForwardLimit=2 unwraps two internal proxy hops
        var trustedCtx = new DefaultHttpContext();
        trustedCtx.Connection.RemoteIpAddress = IPAddress.Parse(internalProxyIp);
        trustedCtx.Request.Scheme = "http";
        trustedCtx.Request.Headers["X-Forwarded-For"] = $"{realClientIp}, {secondPrivateProxyHop}";
        trustedCtx.Request.Headers["X-Forwarded-Proto"] = "https";

        await middleware.Invoke(trustedCtx);

        trustedCtx.Connection.RemoteIpAddress.Should().Be(realClientIp);
        trustedCtx.Request.IsHttps.Should().BeTrue();

        // Direct internet IP NOT in RFC1918/CGNAT cannot spoof headers even when TrustPrivateProxyNetworks is true
        var untrustedPublicIp = IPAddress.Parse("203.0.113.88");
        var spoofCtx = new DefaultHttpContext();
        spoofCtx.Connection.RemoteIpAddress = untrustedPublicIp;
        spoofCtx.Request.Scheme = "http";
        spoofCtx.Request.Headers["X-Forwarded-For"] = "1.2.3.4";
        spoofCtx.Request.Headers["X-Forwarded-Proto"] = "https";

        await middleware.Invoke(spoofCtx);

        spoofCtx.Connection.RemoteIpAddress.Should().Be(untrustedPublicIp);
        spoofCtx.Request.IsHttps.Should().BeFalse();
    }
}
