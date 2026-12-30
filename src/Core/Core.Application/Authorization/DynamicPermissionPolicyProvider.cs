using System.Security.Claims;
using Core.Application.Abstractions;
using Core.Application.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;

namespace Core.Application.Authorization;

/// <summary>
/// Dynamic policy provider that creates policies for any permission on-the-fly.
/// This allows users to create permissions dynamically and they automatically work.
///
/// NOTE: Since permissions are no longer in JWT claims, the assertion resolves them
/// from the server-side IUserPermissionCache via ICurrentUser.
/// </summary>
public class DynamicPermissionPolicyProvider : IAuthorizationPolicyProvider
{
    private readonly DefaultAuthorizationPolicyProvider _fallbackPolicyProvider;
    private readonly IHttpContextAccessor? _httpContextAccessor;
    private const string PermissionPrefix = "Permission:";

    public DynamicPermissionPolicyProvider(IServiceProvider serviceProvider)
    {
        var options =
            serviceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<AuthorizationOptions>>();
        _fallbackPolicyProvider = new DefaultAuthorizationPolicyProvider(options);
        _httpContextAccessor = serviceProvider.GetService<IHttpContextAccessor>();
    }

    public async Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        // Handle dynamic permission policies
        if (policyName.StartsWith(PermissionPrefix, StringComparison.Ordinal))
        {
            var permission = policyName[PermissionPrefix.Length..];

            var policy = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .RequireAssertion(ctx =>
                    AccountPrincipalTypes.HasOperationalUserOrApiKeyClaim(ctx.User)
                )
                .AddRequirements(new PermissionRequiredAttribute(permission))
                .Build();

            return policy;
        }

        // Handle predefined policies
        return policyName switch
        {
            "OperationalUserOnly" => new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .RequireAssertion(ctx =>
                    AccountPrincipalTypes.HasOperationalUserOrApiKeyClaim(ctx.User)
                )
                .Build(),

            "CustomerAccountOnly" => new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .RequireAssertion(ctx =>
                    ctx.User.FindAll(AccountPrincipalTypes.ClaimName).ToArray()
                        is [{ Value: AccountPrincipalTypes.CustomerAccount }]
                    && ctx.User.FindAll("operational_user").ToArray() is [{ Value: "false" }]
                    && ctx.User.FindAll("tenantId").ToArray() is [var tenant]
                    && Guid.TryParse(tenant.Value, out var tenantId)
                    && tenantId != Guid.Empty
                    && !ctx.User.HasClaim(claim => claim.Type == "imp")
                    && IsPluginTokenAllowedForResource(ctx)
                )
                .Build(),

            "PluginTokenOnly" => new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .RequireClaim("operational_user", "false")
                .RequireAssertion(IsStrictPluginTokenForPluginApi)
                .Build(),

            "Authenticated" => new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .RequireAssertion(IsPluginTokenAllowedForResource)
                .Build(),

            "PlatformUserPolicy" => new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .RequireAssertion(ctx =>
                    AccountPrincipalTypes.HasOperationalUserOrApiKeyClaim(ctx.User)
                )
                .RequireAssertion(ctx =>
                {
                    // Global SuperUser must have null/empty tenant ID claim and must not
                    // execute under standing TenantMembership switching mode.
                    var tenantClaim =
                        ctx.User.FindFirst("tenantId")?.Value
                        ?? ctx.User.FindFirst("tenant_id")?.Value;
                    if (!string.IsNullOrEmpty(tenantClaim))
                        return false;

                    var httpContext = ctx.Resource switch
                    {
                        HttpContext httpCtx => httpCtx,
                        AuthorizationFilterContext filterCtx => filterCtx.HttpContext,
                        HubInvocationContext hubCtx => hubCtx.Context.GetHttpContext(),
                        _ => _httpContextAccessor?.HttpContext,
                    };

                    if (
                        httpContext?.Items.TryGetValue(
                            TenantContextRequestItemKeys.ValidatedContextMode,
                            out var modeObj
                        ) == true
                        && string.Equals(
                            modeObj as string,
                            TenantContextRequestItemKeys.MembershipMode,
                            StringComparison.Ordinal
                        )
                    )
                    {
                        return false;
                    }

                    var currentUser = httpContext?.RequestServices?.GetService<ICurrentUser>();
                    return currentUser?.IsMembershipContext != true;
                })
                .Build(),

            _ => await _fallbackPolicyProvider.GetPolicyAsync(policyName),
        };
    }

    public Task<AuthorizationPolicy> GetDefaultPolicyAsync() =>
        _fallbackPolicyProvider.GetDefaultPolicyAsync();

    public Task<AuthorizationPolicy?> GetFallbackPolicyAsync() =>
        _fallbackPolicyProvider.GetFallbackPolicyAsync();

    private static bool IsStrictPluginTokenForPluginApi(AuthorizationHandlerContext ctx)
    {
        var isPluginToken =
            ctx.User.HasClaim("plugin_token", "true")
            || string.Equals(
                ctx.User.FindFirst("scope")?.Value,
                "plugin-api",
                StringComparison.OrdinalIgnoreCase
            );
        if (!isPluginToken)
            return false;

        return IsPluginTokenAllowedForResource(ctx);
    }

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
