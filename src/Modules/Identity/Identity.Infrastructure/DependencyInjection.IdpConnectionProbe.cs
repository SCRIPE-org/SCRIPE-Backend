using Core.Infrastructure.Services;
using Identity.Application.Abstractions;
using Identity.Infrastructure.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Identity.Infrastructure;

/// <summary>
/// Registers the SSRF-guarded HTTP client behind the identity-provider "Test connection" probe.
/// </summary>
public static partial class DependencyInjection
{
    internal static void AddIdpConnectionProbe(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        services.AddSingleton(sp =>
        {
            var allow =
                configuration.GetValue<bool>("Identity:IdpTestConnection:AllowPrivateNetworks")
                && (sp.GetService<IHostEnvironment>()?.IsDevelopment() ?? false);
            return new IdpConnectionProbeOptions(allow);
        });

        services
            .AddHttpClient(
                IdpConnectionProbe.ClientName,
                client =>
                {
                    client.Timeout = TimeSpan.FromSeconds(10);
                }
            )
            .ConfigurePrimaryHttpMessageHandler(CreateSsrfSafeHandler);

        services.AddScoped<IIdpConnectionProbe, IdpConnectionProbe>();
    }

    /// <summary>
    /// Builds a shared SSRF-hardened <see cref="SocketsHttpHandler"/> (no proxy, no auto-redirect,
    /// connect-time private/reserved IP rejection) for outbound IdP probe and OIDC client traffic.
    /// </summary>
    internal static SocketsHttpHandler CreateSsrfSafeHandler(IServiceProvider sp)
    {
        var allowPrivate =
            sp.GetService<IdpConnectionProbeOptions>()?.AllowPrivateNetworks ?? false;
        return SsrfSafeHttpClientHandlerFactory.Create(allowPrivateNetworks: allowPrivate);
    }
}
