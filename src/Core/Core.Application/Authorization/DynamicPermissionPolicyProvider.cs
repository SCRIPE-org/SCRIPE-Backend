using System.Security.Claims;
using Core.Application.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace Core.Application.Authorization;

/// <summary>
/// Dynamic policy provider that creates policies for any permission on-the-fly.
/// This allows admins to create permissions dynamically and they automatically work.
///
/// NOTE: Since permissions are no longer in JWT claims, the assertion resolves them
/// from the server-side IAdminPermissionCache via ICurrentUser.
/// </summary>
public class DynamicPermissionPolicyProvider : IAuthorizationPolicyProvider
{
    private readonly DefaultAuthorizationPolicyProvider _fallbackPolicyProvider;
    private const string PermissionPrefix = "Permission:";

    public DynamicPermissionPolicyProvider(IServiceProvider serviceProvider)
    {
        var options =
            serviceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<AuthorizationOptions>>();
        _fallbackPolicyProvider = new DefaultAuthorizationPolicyProvider(options);
    }

    public async Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        // Handle dynamic permission policies
        if (policyName.StartsWith(PermissionPrefix, StringComparison.Ordinal))
        {
            var permission = policyName[PermissionPrefix.Length..];

            var policy = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .RequireClaim("admin", "true")
                .AddRequirements(new PermissionRequiredAttribute(permission))
                .Build();

            return policy;
        }

        // Handle predefined policies
        return policyName switch
        {
            "AdminOnly" => new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .RequireClaim("admin", "true")
                .Build(),

            "UserOnly" => new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .RequireClaim("admin", "false")
                .RequireAssertion(IsPluginTokenAllowedForResource)
                .Build(),

            "Authenticated" => new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .RequireAssertion(IsPluginTokenAllowedForResource)
                .Build(),

            "PlatformAdminPolicy" => new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .RequireClaim("admin", "true")
                .RequireAssertion(ctx =>
                {
                    // Global SuperAdmin must have null/empty tenant ID claim
                    var tenantClaim =
                        ctx.User.FindFirst("tenantId")?.Value
                        ?? ctx.User.FindFirst("tenant_id")?.Value;
                    return string.IsNullOrEmpty(tenantClaim);
                })
                .Build(),

            _ => await _fallbackPolicyProvider.GetPolicyAsync(policyName),
        };
    }

    public Task<AuthorizationPolicy> GetDefaultPolicyAsync() =>
        _fallbackPolicyProvider.GetDefaultPolicyAsync();

    public Task<AuthorizationPolicy?> GetFallbackPolicyAsync() =>
        _fallbackPolicyProvider.GetFallbackPolicyAsync();

    private static bool IsPluginTokenAllowedForResource(AuthorizationHandlerContext ctx)
    {
        var isPluginToken =
            ctx.User.HasClaim("plugin_token", "true")
            || string.Equals(
                ctx.User.FindFirst("scope")?.Value,
                "plugin-api",
                StringComparison.OrdinalIgnoreCase
            );
        if (!isPluginToken)
            return true;

        var httpCtx =
            ctx.Resource as Microsoft.AspNetCore.Http.HttpContext
            ?? (
                ctx.Resource as Microsoft.AspNetCore.Mvc.Filters.AuthorizationFilterContext
            )?.HttpContext;

        return httpCtx is not null
            && httpCtx.Request.Path.StartsWithSegments(
                "/plugin-api",
                StringComparison.OrdinalIgnoreCase
            );
    }
}
