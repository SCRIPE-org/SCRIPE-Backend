using System.Net;
using System.Reflection;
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
using Microsoft.Extensions.Options;

namespace API.UnitTests.Security;

/// <summary>
/// Unit tests verifying non-development startup guards (<see cref="CentralFederationSecretValidator"/>),
/// global and relay-partitioned rate limiting (<see cref="RateLimitingConfiguration"/>), and controller
/// <see cref="EnableRateLimitingAttribute"/> coverage across Auth and Signup endpoints.
/// </summary>
public sealed class RateLimitingAndHostSecretHardeningTests
{
    private static WebApplicationBuilder CreateProdBuilder(Dictionary<string, string?>? extra = null)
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
                ["Authentication:CentralFederation:EnableCustomDomainFirstPartySessionRelay"] = "true",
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
                ["Authentication:CentralFederation:EnableCustomDomainFirstPartySessionRelay"] = "true",
                ["Authentication:CentralFederation:SessionRelayHmacSecret"] =
                    "prod-hmac-relay-secret-with-over-thirty-two-bytes-entropy",
            }
        );
        validProd.ValidateProductionSecrets().Should().BeSameAs(validProd);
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
    }

    [Theory]
    [InlineData(typeof(SelfServiceSignupController), "GetPricingContext", "read-api")]
    [InlineData(typeof(SelfServiceSignupController), "GetCategories", "read-api")]
    [InlineData(typeof(SelfServiceSignupController), "GetEditions", "read-api")]
    [InlineData(typeof(SelfServiceSignupController), "GetRecommendation", "read-api")]
    [InlineData(typeof(SelfServiceSignupController), "CheckSubdomain", "read-api")]
    [InlineData(typeof(UserAuthController), "Register", "Login")]
    [InlineData(typeof(UserAuthController), "Enable2FA", "Login")]
    [InlineData(typeof(UserAuthController), "GetExternalLogins", "read-api")]
    [InlineData(typeof(UserAuthController), "UnlinkExternalAccount", "mutation-api")]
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
        attr.Should().NotBeNull($"{controllerType.Name}.{methodName} must have [EnableRateLimiting]");
        attr!.PolicyName.Should().Be(expectedPolicy);
    }
}
