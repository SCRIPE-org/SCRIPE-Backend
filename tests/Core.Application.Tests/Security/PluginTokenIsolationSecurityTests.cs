using System.Security.Claims;
using Core.Application.Authorization;
using Core.Infrastructure.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Core.Application.Tests.Security;

public sealed class PluginTokenIsolationSecurityTests
{
    private static ClaimsPrincipal BuildPluginPrincipal(
        Guid? installationId = null,
        Guid? pluginId = null,
        Guid? tenantId = null,
        string userValue = "false",
        string scope = "plugin-api"
    )
    {
        var inst = installationId ?? Guid.NewGuid();
        var plug = pluginId ?? Guid.NewGuid();
        var tenant = tenantId ?? Guid.NewGuid();

        return new ClaimsPrincipal(
            new ClaimsIdentity(
                new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, inst.ToString()),
                    new Claim("installation_id", inst.ToString()),
                    new Claim("plugin_id", plug.ToString()),
                    new Claim("tenantId", tenant.ToString()),
                    new Claim("tenant_id", tenant.ToString()),
                    new Claim("operational_user", userValue),
                    new Claim("plugin_token", "true"),
                    new Claim("scope", scope),
                },
                authenticationType: "Bearer"
            )
        );
    }

    [Theory]
    [InlineData("/plugin-api/v1/context/tenant", true)]
    [InlineData("/plugin-api/v1/data/abc/ns", true)]
    [InlineData("/plugin-api/v1/events/subscribe", true)]
    [InlineData("/api/v1/plugin-gateway/abc/ping", false)]
    [InlineData("/api/v1/contacts", false)]
    [InlineData("/hubs/audit", false)]
    public void IsRequestAllowed_ConfinesPluginTokensToPluginApiRoutes(
        string path,
        bool expectedAllowed
    )
    {
        var principal = BuildPluginPrincipal();
        var allowed = PluginTokenValidationGuard.IsRequestAllowed(principal, path, out var reason);

        Assert.Equal(expectedAllowed, allowed);
        if (!expectedAllowed)
            Assert.NotEmpty(reason);
    }

    [Fact]
    public void IsRequestAllowed_RejectsUserOrMismatchedPluginClaims()
    {
        var userPlugin = BuildPluginPrincipal(userValue: "true");
        Assert.False(
            PluginTokenValidationGuard.IsRequestAllowed(
                userPlugin,
                "/plugin-api/v1/data/a/ns",
                out _
            )
        );

        var mismatched = new ClaimsPrincipal(
            new ClaimsIdentity(
                new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
                    new Claim("installation_id", Guid.NewGuid().ToString()),
                    new Claim("plugin_id", Guid.NewGuid().ToString()),
                    new Claim("tenantId", Guid.NewGuid().ToString()),
                    new Claim("operational_user", "false"),
                    new Claim("plugin_token", "true"),
                },
                authenticationType: "Bearer"
            )
        );
        Assert.False(
            PluginTokenValidationGuard.IsRequestAllowed(
                mismatched,
                "/plugin-api/v1/data/a/ns",
                out _
            )
        );
    }

    [Theory]
    [InlineData("PluginTokenOnly")]
    [InlineData("Authenticated")]
    public async Task DynamicPermissionPolicyProvider_RejectsPluginTokenOutsidePluginApi(
        string policyName
    )
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAuthorization();
        using var provider = services.BuildServiceProvider();

        var policyProvider = new DynamicPermissionPolicyProvider(provider);
        var authService = provider.GetRequiredService<IAuthorizationService>();
        var policy = await policyProvider.GetPolicyAsync(policyName);
        Assert.NotNull(policy);

        var pluginUser = BuildPluginPrincipal();

        var allowedCtx = new DefaultHttpContext();
        allowedCtx.Request.Path = "/plugin-api/v1/context/tenant";
        var allowedResult = await authService.AuthorizeAsync(pluginUser, allowedCtx, policy!);
        Assert.True(allowedResult.Succeeded);

        var deniedCtx = new DefaultHttpContext();
        deniedCtx.Request.Path = "/api/v1/plugin-gateway/inst/ping";
        var deniedResult = await authService.AuthorizeAsync(pluginUser, deniedCtx, policy!);
        Assert.False(deniedResult.Succeeded);

        var humanUser = new ClaimsPrincipal(
            new ClaimsIdentity(
                new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
                    new Claim("operational_user", "false"),
                },
                authenticationType: "Bearer"
            )
        );
        var humanResult = await authService.AuthorizeAsync(humanUser, deniedCtx, policy!);
        if (policyName == "PluginTokenOnly")
            Assert.False(humanResult.Succeeded);
        else
            Assert.True(humanResult.Succeeded);

        var gatewayPolicy = await policyProvider.GetPolicyAsync("CustomerAccountOnly");
        Assert.NotNull(gatewayPolicy);
        Assert.False(
            (await authService.AuthorizeAsync(pluginUser, deniedCtx, gatewayPolicy!)).Succeeded
        );
        var operationalUser = new ClaimsPrincipal(
            new ClaimsIdentity(
                new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
                    new Claim("principal_type", "user"),
                    new Claim("operational_user", "true"),
                },
                authenticationType: "Bearer"
            )
        );
        Assert.False(
            (await authService.AuthorizeAsync(operationalUser, deniedCtx, gatewayPolicy!)).Succeeded
        );
    }
}
