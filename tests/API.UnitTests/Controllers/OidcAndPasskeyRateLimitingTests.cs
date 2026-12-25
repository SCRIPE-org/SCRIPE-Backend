using System.Reflection;
using API.Controllers;
using API.Extensions;
using AstraFlow.Assertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Xunit;

namespace API.UnitTests.Controllers;

/// <summary>
/// Verifies OIDC discovery vs auth rate-limiting policies on <see cref="OidcClientController"/>
/// and default passkey ceremony rate-limit thresholds on <see cref="RateLimitingSettings"/>.
/// </summary>
public sealed class OidcAndPasskeyRateLimitingTests
{
    [Fact]
    public void OidcClientController_ShouldDeclareLoginRateLimitAtClassLevel()
    {
        var classRateLimit =
            typeof(OidcClientController).GetCustomAttribute<EnableRateLimitingAttribute>();

        classRateLimit.Should().NotBeNull();
        classRateLimit!.PolicyName.Should().Be("Login");
    }

    [Theory]
    [InlineData(nameof(OidcClientController.GetAdminProviders), "providers/user")]
    [InlineData(
        nameof(OidcClientController.GetCustomerAccountProviders),
        "providers/customer-account"
    )]
    public void OidcDiscoveryEndpoints_ShouldUsePublicDiscoveryRateLimitAndAllowAnonymous(
        string actionName,
        string expectedRoute
    )
    {
        var method = typeof(OidcClientController).GetMethod(
            actionName,
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly
        );
        method.Should().NotBeNull();
        Assert.Equal(expectedRoute, method!.GetCustomAttribute<HttpGetAttribute>()!.Template);

        var rateLimit = method!.GetCustomAttribute<EnableRateLimitingAttribute>();
        rateLimit.Should().NotBeNull();
        rateLimit!.PolicyName.Should().Be("public-discovery");

        method!.GetCustomAttribute<AllowAnonymousAttribute>().Should().NotBeNull();
    }

    [Theory]
    [InlineData(nameof(OidcClientController.Challenge))]
    [InlineData(nameof(OidcClientController.Callback))]
    [InlineData(nameof(OidcClientController.CompleteWorkspaceSelection))]
    public void OidcAuthFlowEndpoints_ShouldInheritClassLoginRateLimit(string actionName)
    {
        var method = typeof(OidcClientController).GetMethod(
            actionName,
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly
        );
        method.Should().NotBeNull();

        method!.GetCustomAttribute<EnableRateLimitingAttribute>().Should().BeNull();
        method!.GetCustomAttribute<AllowAnonymousAttribute>().Should().NotBeNull();
    }

    [Fact]
    public void RateLimitingSettings_ShouldDefaultPasskeyAuthLimitTo12()
    {
        var settings = new RateLimitingSettings();

        settings.PasskeyAuthLimit.Should().Be(12);
    }
}
