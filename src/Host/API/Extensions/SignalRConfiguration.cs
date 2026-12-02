using Core.Application.Abstractions;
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
        services.AddSingleton<AuditHubSubscriptionRegistry>();
        services.AddSingleton<IAuditHubSubscriptionRegistry>(sp =>
            sp.GetRequiredService<AuditHubSubscriptionRegistry>()
        );
        services.AddHostedService(sp => sp.GetRequiredService<AuditHubSubscriptionRegistry>());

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
        endpoints.MapHub<AuditHub>(
            "/hubs/audit",
            options =>
            {
                // Permission invalidation also removes tracked AuditHub groups. Closing at token
                // expiry remains the backstop for the authenticated principal on long-lived sockets.
                options.CloseOnAuthenticationExpiration = true;
            }
        );
        endpoints.MapHub<NotificationHub>(
            "/hubs/notifications",
            options =>
            {
                options.CloseOnAuthenticationExpiration = true;
            }
        );

        // Future hubs can be added here:
        // endpoints.MapHub<ChatHub>("/hubs/chat");

        return endpoints;
    }
}
