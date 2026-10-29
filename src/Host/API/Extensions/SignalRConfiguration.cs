
using Core.Infrastructure.Hubs;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace API.Extensions;

/// <summary>
/// SignalR configuration extension — centralizes hub registration and options.
/// Follows the same pattern as CorsConfiguration, RateLimitingConfiguration, etc.
/// </summary>
public static class SignalRConfiguration
{
    /// <summary>
    /// Register SignalR services with JSON serialization options.
    /// </summary>
    public static IServiceCollection AddSignalRConfiguration(this IServiceCollection services)
    {
        services.AddSignalR(options =>
        {
            // Connection limits
            options.MaximumReceiveMessageSize = 64 * 1024; // 64 KB max message
            options.StreamBufferCapacity = 10;
            options.EnableDetailedErrors =
                Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") == "Development";

            // Timeouts
            options.ClientTimeoutInterval = TimeSpan.FromSeconds(60);
            options.KeepAliveInterval = TimeSpan.FromSeconds(15);
            options.HandshakeTimeout = TimeSpan.FromSeconds(15);
        });

        return services;
    }

    /// <summary>
    /// Map all SignalR hub endpoints.
    /// Call after UseAuthentication/UseAuthorization.
    /// </summary>
    public static IEndpointRouteBuilder MapSignalRHubs(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapHub<AuditHub>("/hubs/audit", options =>
        {
            // Hub principals and group membership are cached for the connection lifetime.
            // Close at token expiry so revoked/changed permissions cannot outlive the access token.
            options.CloseOnAuthenticationExpiration = true;
        });
        endpoints.MapHub<NotificationHub>("/hubs/notifications");

        // Future hubs can be added here:
        // endpoints.MapHub<ChatHub>("/hubs/chat");

        return endpoints;
    }
}
