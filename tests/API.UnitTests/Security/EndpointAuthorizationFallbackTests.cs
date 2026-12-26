using System.Reflection;
using System.Security.Claims;
using API.Controllers;
using API.Extensions;
using AstraFlow.Assertions;
using Core.Application.Authorization;
using Identity.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using RateLimiterOptions = Microsoft.AspNetCore.RateLimiting.RateLimiterOptions;

namespace API.UnitTests.Security;

/// <summary>
/// Regression tests verifying fail-closed authorization <c>FallbackPolicy</c> registration,
/// explicit <c>[AllowAnonymous]</c> coverage across all API controllers and public health probes,
/// and <c>public-discovery</c> rate-limiting bindings on OIDC provider discovery endpoints.
/// </summary>
public sealed class EndpointAuthorizationFallbackTests
{
    [Fact]
    public void AllApiControllerActions_MustDeclareAuthorizeOrAllowAnonymousMetadata()
    {
        var apiAssembly = typeof(OidcClientController).Assembly;
        var controllerTypes = apiAssembly
            .GetTypes()
            .Where(t =>
                typeof(ControllerBase).IsAssignableFrom(t)
                && t is { IsAbstract: false, IsPublic: true }
            );

        var unannotatedActions = new List<string>();

        foreach (var controller in controllerTypes)
        {
            var classAttrs = controller.GetCustomAttributes(inherit: true);
            var controllerHasGate = classAttrs.Any(a => a is IAuthorizeData or IAllowAnonymous);

            var actions = controller
                .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(m => !m.IsSpecialName && m.GetCustomAttribute<NonActionAttribute>() is null);

            foreach (var action in actions)
            {
                var actionAttrs = action.GetCustomAttributes(inherit: true);
                var actionHasGate = actionAttrs.Any(a => a is IAuthorizeData or IAllowAnonymous);
                if (!controllerHasGate && !actionHasGate)
                {
                    unannotatedActions.Add($"{controller.Name}.{action.Name}");
                }
            }
        }

        unannotatedActions.Should().BeEmpty();
    }

    [Theory]
    [InlineData(typeof(OidcLoginController), nameof(OidcLoginController.Login))]
    [InlineData(typeof(OidcLoginController), nameof(OidcLoginController.Logout))]
    [InlineData(typeof(OidcServerController), nameof(OidcServerController.Authorize))]
    [InlineData(typeof(OidcServerController), nameof(OidcServerController.Exchange))]
    [InlineData(typeof(OidcClientController), nameof(OidcClientController.GetUserProviders))]
    [InlineData(
        typeof(OidcClientController),
        nameof(OidcClientController.GetCustomerAccountProviders)
    )]
    [InlineData(typeof(StripeWebhooksController), nameof(StripeWebhooksController.HandleWebhook))]
    [InlineData(typeof(PaymobWebhooksController), nameof(PaymobWebhooksController.HandleWebhook))]
    [InlineData(typeof(PayPalWebhooksController), nameof(PayPalWebhooksController.HandleWebhook))]
    [InlineData(
        typeof(StripeConnectWebhooksController),
        nameof(StripeConnectWebhooksController.HandleConnectWebhook)
    )]
    [InlineData(
        typeof(SignupCheckoutController),
        nameof(SignupCheckoutController.CreateCheckoutSession)
    )]
    [InlineData(
        typeof(SignupCheckoutController),
        nameof(SignupCheckoutController.GetCheckoutStatus)
    )]
    public void IntentionallyPublicEndpoints_MustDeclareAllowAnonymous(
        Type controllerType,
        string actionName
    )
    {
        var method = controllerType.GetMethod(
            actionName,
            BindingFlags.Public | BindingFlags.Instance
        );
        method.Should().NotBeNull();

        var hasAllowAnonymous = method!
            .GetCustomAttributes(inherit: true)
            .Concat(controllerType.GetCustomAttributes(inherit: true))
            .Any(attr => attr is IAllowAnonymous);

        hasAllowAnonymous.Should().BeTrue();
    }

    [Theory]
    [InlineData(nameof(OidcClientController.GetUserProviders))]
    [InlineData(nameof(OidcClientController.GetCustomerAccountProviders))]
    public void OidcProviderDiscoveryActions_UsePublicDiscoveryRateLimitingPolicy(string actionName)
    {
        var method = typeof(OidcClientController).GetMethod(
            actionName,
            BindingFlags.Public | BindingFlags.Instance
        );
        method.Should().NotBeNull();

        var rateLimitAttr = method!.GetCustomAttribute<EnableRateLimitingAttribute>();
        rateLimitAttr.Should().NotBeNull();
        rateLimitAttr!.PolicyName.Should().Be("public-discovery");

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?> { ["RateLimiting:Enabled"] = "true" }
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
        var policyMap = (System.Collections.IDictionary)policyMapProp!.GetValue(options)!;
        policyMap.Contains("public-discovery").Should().BeTrue();
    }

    [Fact]
    public async Task IdentityFallbackAuthorization_RequiresAuthenticatedUserByDefault()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddHttpContextAccessor();
        services.AddIdentityFallbackAuthorization();
        services.AddSingleton<IAuthorizationPolicyProvider, DynamicPermissionPolicyProvider>();
        using var sp = services.BuildServiceProvider();

        var authOptions = sp.GetRequiredService<IOptions<AuthorizationOptions>>().Value;
        authOptions.FallbackPolicy.Should().NotBeNull();
        authOptions
            .FallbackPolicy!.Requirements.OfType<DenyAnonymousAuthorizationRequirement>()
            .Should()
            .NotBeEmpty();

        var policyProvider = sp.GetRequiredService<IAuthorizationPolicyProvider>();
        var resolvedFallback = await policyProvider.GetFallbackPolicyAsync();
        resolvedFallback.Should().NotBeNull();

        var authService = sp.GetRequiredService<IAuthorizationService>();
        var anonymousPrincipal = new ClaimsPrincipal(new ClaimsIdentity());
        var unauthenticatedResult = await authService.AuthorizeAsync(
            anonymousPrincipal,
            resource: null,
            resolvedFallback!
        );
        unauthenticatedResult.Succeeded.Should().BeFalse();

        var authenticatedPrincipal = new ClaimsPrincipal(
            new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "user-1")], "Bearer")
        );
        var authenticatedResult = await authService.AuthorizeAsync(
            authenticatedPrincipal,
            resource: null,
            resolvedFallback!
        );
        authenticatedResult.Succeeded.Should().BeTrue();
    }

    [Fact]
    public void HealthCheckEndpoints_AllowAnonymousOnPublicProbes_AndRequireAuthOnDetailedRoutes()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddRouting();
        builder.Services.AddHealthChecks();
        builder.Services.AddIdentityFallbackAuthorization();

        using var app = builder.Build();
        app.MapHealthCheckEndpoints();

        var endpoints = ((IEndpointRouteBuilder)app)
            .DataSources.SelectMany(ds => ds.Endpoints)
            .OfType<RouteEndpoint>()
            .ToDictionary(
                e => e.RoutePattern.RawText ?? string.Empty,
                e => e,
                StringComparer.OrdinalIgnoreCase
            );

        foreach (var publicProbe in new[] { "/health/live", "/health/startup", "/health/ready" })
        {
            endpoints.ContainsKey(publicProbe).Should().BeTrue();
            endpoints[publicProbe].Metadata.GetMetadata<IAllowAnonymous>().Should().NotBeNull();
        }

        endpoints["/health"].Metadata.GetMetadata<IAllowAnonymous>().Should().BeNull();
        endpoints["/health"].Metadata.GetMetadata<IAuthorizeData>().Should().NotBeNull();

        endpoints["/health/deep"].Metadata.GetMetadata<IAllowAnonymous>().Should().BeNull();
        var deepAuth = endpoints["/health/deep"].Metadata.GetMetadata<IAuthorizeData>();
        deepAuth.Should().NotBeNull();
        deepAuth!.Policy.Should().Be("PlatformAdminPolicy");
    }
}
