using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace Core.Application.Authorization;

/// <summary>
/// Dynamic policy provider that creates policies for any permission on-the-fly.
/// This allows admins to create permissions dynamically and they automatically work.
/// </summary>
public class DynamicPermissionPolicyProvider : IAuthorizationPolicyProvider
{
    private readonly DefaultAuthorizationPolicyProvider _fallbackPolicyProvider;
    private const string PermissionPrefix = "Permission:";

    public DynamicPermissionPolicyProvider(IServiceProvider serviceProvider)
    {
        var options = serviceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<AuthorizationOptions>>();
        _fallbackPolicyProvider = new DefaultAuthorizationPolicyProvider(options);
    }

    public async Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        // Handle dynamic permission policies
        if (policyName.StartsWith(PermissionPrefix))
        {
            var permission = policyName[PermissionPrefix.Length..];
            
            var policy = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .RequireClaim("admin", "true")
                .RequireAssertion(context =>
                {
                    var permissions = context.User.FindAll("permission").Select(c => c.Value);
                    return permissions.Contains(permission);
                })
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
                .Build(),

            "Authenticated" => new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build(),

            _ => await _fallbackPolicyProvider.GetPolicyAsync(policyName)
        };
    }

    public Task<AuthorizationPolicy> GetDefaultPolicyAsync() =>
        _fallbackPolicyProvider.GetDefaultPolicyAsync();

    public Task<AuthorizationPolicy?> GetFallbackPolicyAsync() =>
        _fallbackPolicyProvider.GetFallbackPolicyAsync();
}
