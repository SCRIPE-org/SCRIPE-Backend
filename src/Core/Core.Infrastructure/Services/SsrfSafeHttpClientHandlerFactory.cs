using System.Net;
using System.Net.Sockets;

namespace Core.Infrastructure.Services;

/// <summary>
/// Builds SSRF-hardened <see cref="SocketsHttpHandler"/> instances for outbound HTTP clients.
/// Enforces <c>AllowAutoRedirect = false</c>, <c>UseProxy = false</c>, bounded connect timeout,
/// bounded pooled connection lifetime, and connect-time blocking of private/reserved IP ranges
/// directly against resolved socket addresses to mitigate DNS rebinding and redirect SSRF.
/// </summary>
public static class SsrfSafeHttpClientHandlerFactory
{
    private static readonly TimeSpan DefaultConnectTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan DefaultPooledConnectionLifetime = TimeSpan.FromMinutes(2);

    /// <summary>
    /// Creates an SSRF-hardened <see cref="SocketsHttpHandler"/> configured to reject private,
    /// loopback, link-local, and reserved IP targets unless explicitly allowed.
    /// </summary>
    public static SocketsHttpHandler Create(
        TimeSpan? connectTimeout = null,
        TimeSpan? pooledConnectionLifetime = null,
        bool allowPrivateNetworks = false
    ) =>
        new()
        {
            AllowAutoRedirect = false,
            UseProxy = false,
            ConnectTimeout = connectTimeout ?? DefaultConnectTimeout,
            PooledConnectionLifetime = pooledConnectionLifetime ?? DefaultPooledConnectionLifetime,
            ConnectCallback = async (context, cancellationToken) =>
            {
                var addresses = await ResolveAndValidateAddressesAsync(
                    context.DnsEndPoint.Host,
                    allowPrivateNetworks,
                    dnsResolver: null,
                    cancellationToken
                );

                var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                try
                {
                    await socket.ConnectAsync(
                        addresses,
                        context.DnsEndPoint.Port,
                        cancellationToken
                    );
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch
                {
                    socket.Dispose();
                    throw;
                }
            },
        };

    /// <summary>
    /// Resolves <paramref name="host"/> and verifies none of the resulting addresses belong to
    /// private or reserved networks (unless <paramref name="allowPrivateNetworks"/> is enabled).
    /// Connecting directly to the returned addresses closes the DNS-rebinding TOCTOU window.
    /// </summary>
    public static async ValueTask<IPAddress[]> ResolveAndValidateAddressesAsync(
        string host,
        bool allowPrivateNetworks = false,
        Func<string, CancellationToken, Task<IPAddress[]>>? dnsResolver = null,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(host))
            throw new HttpRequestException("Outbound HTTP target host cannot be empty.");

        var addresses = IPAddress.TryParse(host, out var literalIp)
            ? [literalIp]
            : await (dnsResolver ?? Dns.GetHostAddressesAsync)(host, cancellationToken);

        if (addresses.Length == 0)
            throw new HttpRequestException(
                $"Outbound HTTP target host '{host}' could not be resolved."
            );

        if (
            !allowPrivateNetworks
            && addresses.Any(WebhookDeliveryEngine.IsPrivateOrReservedIp)
        )
        {
            throw new HttpRequestException(
                $"Outbound HTTP connection to private or reserved host '{host}' is blocked by SSRF policy."
            );
        }

        return addresses;
    }
}
