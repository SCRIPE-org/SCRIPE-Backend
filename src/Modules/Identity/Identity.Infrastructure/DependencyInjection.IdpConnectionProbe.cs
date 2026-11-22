using System.Net;
using System.Net.Sockets;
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
    private static void AddIdpConnectionProbe(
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
        return new SocketsHttpHandler
        {
            UseProxy = false,
            AllowAutoRedirect = false,
            ConnectTimeout = TimeSpan.FromSeconds(5),
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
            // Connect-time validation: DNS rebinding cannot swap in a private address after
            // pre-flight URL host checks.
            ConnectCallback = async (context, ct) =>
            {
                var addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, ct);
                if (addresses.Length == 0)
                    throw new InvalidOperationException(
                        $"SSRF blocked: no addresses for {context.DnsEndPoint.Host}"
                    );

                if (!allowPrivate && addresses.Any(WebhookDeliveryEngine.IsPrivateOrReservedIp))
                    throw new InvalidOperationException(
                        $"SSRF blocked: {context.DnsEndPoint.Host} resolves to a private or reserved address"
                    );

                var socket = new Socket(SocketType.Stream, ProtocolType.Tcp);
                try
                {
                    await socket.ConnectAsync(addresses[0], context.DnsEndPoint.Port, ct);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch
                {
                    socket.Dispose();
                    throw;
                }
            },
        };
    }
}
