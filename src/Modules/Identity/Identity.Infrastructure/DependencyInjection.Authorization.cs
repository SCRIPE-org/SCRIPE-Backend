using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace Identity.Infrastructure;

/// <summary>
/// Registers fail-closed default authorization policies for all HTTP endpoints.
/// </summary>
public static partial class DependencyInjection
{
    /// <summary>
    /// Configures ASP.NET Core authorization with a fail-closed <c>FallbackPolicy</c> so any
    /// endpoint lacking explicit authorization metadata or <c>[AllowAnonymous]</c> rejects
    /// unauthenticated requests by default.
    /// </summary>
    /// <param name="services">The dependency injection service collection.</param>
    /// <returns>The updated <see cref="IServiceCollection"/> for chaining.</returns>
    public static IServiceCollection AddIdentityFallbackAuthorization(
        this IServiceCollection services
    )
    {
        services.AddAuthorization(options =>
        {
            options.FallbackPolicy = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build();
        });

        return services;
    }
}
