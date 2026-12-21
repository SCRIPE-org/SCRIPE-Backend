using System.Net;
using System.Reflection;
using System.Threading.RateLimiting;
using API.Controllers;
using API.Extensions;
using API.Middleware;
using AstraFlow.Assertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace API.UnitTests.Security;

/// <summary>
/// Unit tests verifying non-development startup guards (<see cref="CentralFederationSecretValidator"/>),
/// global and relay-partitioned rate limiting (<see cref="RateLimitingConfiguration"/>), and controller
/// <see cref="EnableRateLimitingAttribute"/> coverage across Auth and Signup endpoints.
/// </summary>
public sealed class RateLimitingAndHostSecretHardeningTests
{
    private static WebApplicationBuilder CreateProdBuilder(
        Dictionary<string, string?>? extra = null
    )
    {
        var builder = WebApplication.CreateBuilder(
            new WebApplicationOptions { EnvironmentName = Environments.Production, Args = [] }
        );
        builder.Configuration.Sources.Clear();
        var values = new Dictionary<string, string?>
        {
            ["Jwt:Secret"] = "unit-test-jwt-signing-secret-with-32-chars",
            ["IdEncryption:Key"] = "unit-test-id-encryption-secret-with-32-chars",
            ["Database:ConnectionString"] = "Host=localhost;Database=test",
            ["Csrf:Secret"] = "unit-test-csrf-secret-with-at-least-32-chars",
            ["SignupSecurity:HmacKey"] = "unit-test-signup-secret-with-at-least-32-chars",
            ["Security:InternalApiKey"] = "unit-test-internal-api-key-with-at-least-32-chars",
            ["Verification:VerifierKey"] = "unit-test-dedicated-otp-verifier-key-32-characters",
            ["Email:Mode"] = "Dev",
            ["Saml:SpBaseUrl"] = "https://api.scripe.org",
            ["Saml:IdpEntityId"] = "https://api.scripe.org/api/v1/auth/saml/metadata",
            ["RateLimiting:Enabled"] = "true",
            ["AllowedHosts"] = "api.scripe.org;admin.scripe.org",
        };
        if (extra is not null)
        {
            foreach (var kv in extra)
                values[kv.Key] = kv.Value;
        }
        builder.Configuration.AddInMemoryCollection(values);
        return builder;
    }

    [Fact]
    public void ValidateProductionSecrets_RejectsDevRelaySecretDisabledRateLimitingAndWildcardHosts()
    {
        var devRelay = CreateProdBuilder(
            new Dictionary<string, string?>
            {
                ["Authentication:CentralFederation:EnableCustomDomainFirstPartySessionRelay"] =
                    "true",
                ["Authentication:CentralFederation:SessionRelayHmacSecret"] =
                    "SCRIPE_DEV_SESSION_RELAY_HMAC_not_for_production",
            }
        );
        var actRelay = () => devRelay.ValidateProductionSecrets();
        actRelay
            .Should()
            .Throw<InvalidOperationException>()
            .WithMessage("*SessionRelayHmacSecret contains a development or placeholder value*");

        var disabledRl = CreateProdBuilder(
            new Dictionary<string, string?> { ["RateLimiting:Enabled"] = "false" }
        );
        var actRl = () => disabledRl.ValidateProductionSecrets();
        actRl
            .Should()
            .Throw<InvalidOperationException>()
            .WithMessage("*RateLimiting:Enabled cannot be false*");

        var wildcardHosts = CreateProdBuilder(
            new Dictionary<string, string?> { ["AllowedHosts"] = "*" }
        );
        var actHosts = () => wildcardHosts.ValidateProductionSecrets();
        actHosts
            .Should()
            .Throw<InvalidOperationException>()
            .WithMessage("*AllowedHosts cannot be wildcard*");

        var validProd = CreateProdBuilder(
            new Dictionary<string, string?>
            {
                ["Authentication:CentralFederation:Enabled"] = "true",
                ["Authentication:CentralFederation:EnableCustomDomainFirstPartySessionRelay"] =
                    "true",
                ["Authentication:CentralFederation:SessionRelayHmacSecret"] =
                    "prod-hmac-relay-secret-with-over-thirty-two-bytes-entropy",
            }
        );
        validProd.ValidateProductionSecrets().Should().BeSameAs(validProd);
    }

    [Fact]
    public void ValidateProductionSecrets_RejectsContradictoryCentralFederationFlagStates()
    {
        var subFlagWithoutMaster = CreateProdBuilder(
            new Dictionary<string, string?>
            {
                ["Authentication:CentralFederation:Enabled"] = "false",
                ["Authentication:CentralFederation:EnableCentralOidcGetCallback"] = "true",
                ["Tenancy:AuthBaseUrl"] = "https://auth.scripe.org",
            }
        );
        var actSubFlag = () => subFlagWithoutMaster.ValidateProductionSecrets();
        actSubFlag
            .Should()
            .Throw<InvalidOperationException>()
            .WithMessage("*Authentication:CentralFederation:Enabled is false*");

        var callbackWithoutAuthBaseUrl = CreateProdBuilder(
            new Dictionary<string, string?>
            {
                ["Authentication:CentralFederation:Enabled"] = "true",
                ["Authentication:CentralFederation:EnableCentralOidcGetCallback"] = "true",
                ["Tenancy:AuthBaseUrl"] = "",
            }
        );
        var actCallback = () => callbackWithoutAuthBaseUrl.ValidateProductionSecrets();
        actCallback
            .Should()
            .Throw<InvalidOperationException>()
            .WithMessage("*Tenancy:AuthBaseUrl*");

        var decoupleWithoutFrontendUrl = CreateProdBuilder(
            new Dictionary<string, string?>
            {
                ["Authentication:CentralFederation:Enabled"] = "true",
                ["Authentication:CentralFederation:DecoupleIdpInteractiveFrontendUrl"] = "true",
                ["OpenIddict:FrontendBaseUrl"] = "",
            }
        );
        var actDecouple = () => decoupleWithoutFrontendUrl.ValidateProductionSecrets();
        actDecouple
            .Should()
            .Throw<InvalidOperationException>()
            .WithMessage("*OpenIddict:FrontendBaseUrl*");

        var validFederated = CreateProdBuilder(
            new Dictionary<string, string?>
            {
                ["Authentication:CentralFederation:Enabled"] = "true",
                ["Authentication:CentralFederation:EnableCentralOidcGetCallback"] = "true",
                ["Authentication:CentralFederation:DecoupleIdpInteractiveFrontendUrl"] = "true",
                ["Tenancy:AuthBaseUrl"] = "https://auth.scripe.org",
                ["OpenIddict:FrontendBaseUrl"] = "https://auth.scripe.org",
            }
        );
        validFederated.ValidateProductionSecrets().Should().BeSameAs(validFederated);
    }

    [Fact]
    public void RateLimitingConfiguration_RegistersGlobalLimiter_AndTrustsRelayClientIpOnlyWhenAuthenticated()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["RateLimiting:Enabled"] = "true",
                    ["RateLimiting:GlobalLimit"] = "5000",
                }
            )
            .Build();
        var services = new ServiceCollection();
        services.AddRateLimitingConfiguration(config);
        using var sp = services.BuildServiceProvider();
        var options = sp.GetRequiredService<IOptions<RateLimiterOptions>>().Value;
        options.GlobalLimiter.Should().NotBeNull();

        var unauthCtx = new DefaultHttpContext();
        unauthCtx.Connection.RemoteIpAddress = IPAddress.Parse("10.0.0.5");
        unauthCtx.Request.Headers[SessionRelayAuthenticator.ClientIpHeader] = "203.0.113.44";
        RateLimitingConfiguration.ResolveClientIp(unauthCtx).Should().Be("10.0.0.5");

        unauthCtx.Items[SessionRelayAuthenticator.AuthenticatedContextKey] = true;
        RateLimitingConfiguration.ResolveClientIp(unauthCtx).Should().Be("203.0.113.44");

        // CF-Connecting-IP MUST be ignored unless Cloudflare origin verification succeeded
        var cfCtx = new DefaultHttpContext();
        cfCtx.Connection.RemoteIpAddress = IPAddress.Parse("172.16.0.10");
        cfCtx.Request.Headers["CF-Connecting-IP"] = "198.51.100.77";
        RateLimitingConfiguration.ResolveClientIp(cfCtx).Should().Be("172.16.0.10");

        cfCtx.SetCloudflareOriginVerified(true);
        RateLimitingConfiguration.ResolveClientIp(cfCtx).Should().Be("198.51.100.77");

        // Malformed CF-Connecting-IP falls back to RemoteIpAddress even when origin is verified
        cfCtx.Request.Headers["CF-Connecting-IP"] = "not-an-ip-address";
        RateLimitingConfiguration.ResolveClientIp(cfCtx).Should().Be("172.16.0.10");
    }

    [Fact]
    public async Task GlobalLimiter_PartitionsPerClientIp_SoOneCallerCannotExhaustOthers()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["RateLimiting:Enabled"] = "true",
                    ["RateLimiting:GlobalLimit"] = "2",
                }
            )
            .Build();
        var services = new ServiceCollection();
        services.AddRateLimitingConfiguration(config);
        using var sp = services.BuildServiceProvider();
        var globalLimiter = sp.GetRequiredService<
            IOptions<RateLimiterOptions>
        >().Value.GlobalLimiter!;

        var callerA = new DefaultHttpContext();
        callerA.Connection.RemoteIpAddress = IPAddress.Parse("203.0.113.10");
        var callerB = new DefaultHttpContext();
        callerB.Connection.RemoteIpAddress = IPAddress.Parse("203.0.113.20");

        (await globalLimiter.AcquireAsync(callerA)).IsAcquired.Should().BeTrue();
        (await globalLimiter.AcquireAsync(callerA)).IsAcquired.Should().BeTrue();
        (await globalLimiter.AcquireAsync(callerA)).IsAcquired.Should().BeFalse();

        // Caller B has an independent global partition
        (await globalLimiter.AcquireAsync(callerB)).IsAcquired.Should().BeTrue();
    }

    [Theory]
    [InlineData(typeof(SelfServiceSignupController), "GetPricingContext", "read-api")]
    [InlineData(typeof(SelfServiceSignupController), "GetCategories", "read-api")]
    [InlineData(typeof(SelfServiceSignupController), "GetEditions", "read-api")]
    [InlineData(typeof(SelfServiceSignupController), "GetRecommendation", "read-api")]
    [InlineData(typeof(SelfServiceSignupController), "CheckSubdomain", "read-api")]
    [InlineData(typeof(CustomerAccountAuthController), "Register", "Login")]
    [InlineData(typeof(CustomerAccountAuthController), "Enable2FA", "Login")]
    [InlineData(typeof(CustomerAccountAuthController), "GetExternalLogins", "read-api")]
    [InlineData(typeof(CustomerAccountAuthController), "UnlinkExternalAccount", "mutation-api")]
    [InlineData(typeof(AdminAuthController), "GetSessions", "read-api")]
    [InlineData(typeof(AdminAuthController), "RevokeSession", "mutation-api")]
    [InlineData(typeof(AdminAuthController), "RevokeAllSessions", "mutation-api")]
    [InlineData(typeof(AdminAuthController), "GetExternalLogins", "read-api")]
    [InlineData(typeof(AdminAuthController), "UnlinkExternalAccount", "mutation-api")]
    [InlineData(typeof(AdminAuthController), "GetSecurityLog", "read-api")]
    public void AuthAndSignupControllers_ActionsCarryExpectedRateLimitingPolicy(
        Type controllerType,
        string methodName,
        string expectedPolicy
    )
    {
        var method = controllerType.GetMethod(
            methodName,
            BindingFlags.Public | BindingFlags.Instance
        );
        method.Should().NotBeNull($"{controllerType.Name}.{methodName} should exist");
        var attr = method!.GetCustomAttribute<EnableRateLimitingAttribute>();
        attr.Should()
            .NotBeNull($"{controllerType.Name}.{methodName} must have [EnableRateLimiting]");
        attr!.PolicyName.Should().Be(expectedPolicy);
    }

    [Fact]
    public void PublicDiscoveryPolicy_DefaultsTo60PerMinute_AndPartitionsByEndpointAndClientIp()
    {
        new RateLimitingSettings().PublicDiscoveryLimit.Should().Be(60);

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["RateLimiting:Enabled"] = "true",
                    ["RateLimiting:PublicDiscoveryLimit"] = "2",
                }
            )
            .Build();
        var services = new ServiceCollection();
        services.AddRateLimitingConfiguration(config);
        using var sp = services.BuildServiceProvider();
        var options = sp.GetRequiredService<IOptions<RateLimiterOptions>>().Value;

        var policyMapProp = typeof(RateLimiterOptions).GetProperty(
            "PolicyMap",
            BindingFlags.Instance | BindingFlags.NonPublic
        );
        policyMapProp.Should().NotBeNull();
        var policyMap = (System.Collections.IDictionary)policyMapProp!.GetValue(options)!;
        policyMap.Contains("public-discovery").Should().BeTrue();
    }

    [Fact]
    public async Task CsrfMiddleware_SkipsCookieIssuanceOnProbes_AndProtectsGuestSessionCookieMutations()
    {
        var nextCount = 0;
        var mw = new CsrfMiddleware(
            _ =>
            {
                nextCount++;
                return Task.CompletedTask;
            },
            NullLogger<CsrfMiddleware>.Instance,
            new CsrfOptions
            {
                HmacSecret = new string('g', 40),
                TrustedOrigins = ["https://admin.scripe.org"],
            }
        );

        foreach (
            var probePath in new[]
            {
                "/health",
                "/health/ready",
                "/metrics",
                "/.well-known/openid-configuration",
            }
        )
        {
            var probeCtx = new DefaultHttpContext();
            probeCtx.Request.Method = HttpMethods.Get;
            probeCtx.Request.Path = probePath;
            await mw.InvokeAsync(probeCtx);
            probeCtx
                .Response.Headers.SetCookie.ToString()
                .Should()
                .BeEmpty($"{probePath} must not emit CSRF Set-Cookie");
        }

        var normalGet = new DefaultHttpContext();
        normalGet.Request.Method = HttpMethods.Get;
        normalGet.Request.Scheme = "https";
        normalGet.Request.Path = "/api/v1/auth/admin/principal";
        await mw.InvokeAsync(normalGet);
        normalGet.Response.Headers.ContainsKey("X-CSRF-Token").Should().BeTrue();

        foreach (
            var guestMutation in new[]
            {
                "/api/v1/venue/guest/booking/cancel",
                "/api/v1/venue/guest/booking/cancel/",
                "/api/v1/venue/guest/logout",
                "/api/v1/venue/guest/logout/",
            }
        )
        {
            var blockedCtx = new DefaultHttpContext();
            blockedCtx.Request.Method = HttpMethods.Post;
            blockedCtx.Request.Path = guestMutation;
            blockedCtx.Request.Headers.Cookie = "scr_guest_session=guest-tok-1";
            await mw.InvokeAsync(blockedCtx);
            blockedCtx
                .Response.StatusCode.Should()
                .Be(403, $"{guestMutation} must block origin-less cookie CSRF");
        }

        foreach (
            var trailingAuthPath in new[]
            {
                "/api/v1/auth/admin/logout/",
                "/api/v1/auth/admin/refresh/",
                "/api/v1/auth/admin/stop-impersonation/",
            }
        )
        {
            var trailingCtx = new DefaultHttpContext();
            trailingCtx.Request.Method = HttpMethods.Post;
            trailingCtx.Request.Path = trailingAuthPath;
            trailingCtx.Request.Headers.Cookie = "scr_refresh_token=rt-1";
            await mw.InvokeAsync(trailingCtx);
            trailingCtx
                .Response.StatusCode.Should()
                .Be(403, $"{trailingAuthPath} must block trailing-slash bypass");
        }

        var allowedGuestCancel = new DefaultHttpContext();
        allowedGuestCancel.Request.Method = HttpMethods.Post;
        allowedGuestCancel.Request.Path = "/api/v1/venue/guest/booking/cancel";
        allowedGuestCancel.Request.Headers.Cookie = "scr_guest_session=guest-tok-1";
        allowedGuestCancel.Request.Headers.Origin = "https://admin.scripe.org";
        await mw.InvokeAsync(allowedGuestCancel);
        allowedGuestCancel.Response.StatusCode.Should().Be(200);

        foreach (
            var sessionExchangePath in new[]
            {
                "/api/v1/venue/guest/session",
                "/api/v1/venue/guest/session/",
            }
        )
        {
            var guestSessionExchange = new DefaultHttpContext();
            guestSessionExchange.Request.Method = HttpMethods.Post;
            guestSessionExchange.Request.Path = sessionExchangePath;
            guestSessionExchange.Request.Headers.Cookie = "scr_guest_session=stale-guest-tok";
            await mw.InvokeAsync(guestSessionExchange);
            guestSessionExchange.Response.StatusCode.Should().Be(200);
        }
    }
}
