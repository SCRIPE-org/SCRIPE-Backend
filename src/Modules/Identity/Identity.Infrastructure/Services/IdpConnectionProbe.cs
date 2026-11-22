using System.Net;
using System.Net.Sockets;
using Core.Infrastructure.Services;
using Identity.Application.Abstractions;

namespace Identity.Infrastructure.Services;

/// <summary>
/// SSRF-hardened <see cref="IIdpConnectionProbe"/>: HTTPS only, no URL credentials, no redirects,
/// connect-time private/reserved address rejection (DNS-rebinding safe), 10s timeout, 1 MiB body cap.
/// </summary>
public sealed class IdpConnectionProbe : IIdpConnectionProbe
{
    /// <summary>Named <see cref="HttpClient"/> registration used by this probe.</summary>
    public const string ClientName = "IdpConnectionProbe";

    private const int MaxBodyBytes = 1024 * 1024;

    private static readonly string[] BlockedHostSuffixes =
    [
        ".localhost",
        ".local",
        ".internal",
        ".intranet",
        ".lan",
        ".corp",
        ".home",
    ];

    private static readonly HashSet<string> BlockedHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "localhost",
        "metadata",
        "metadata.google.internal",
        "instance-data",
    };

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IdpConnectionProbeOptions _options;

    /// <summary>Initializes a new instance of <see cref="IdpConnectionProbe"/>.</summary>
    public IdpConnectionProbe(
        IHttpClientFactory httpClientFactory,
        IdpConnectionProbeOptions options
    )
    {
        _httpClientFactory = httpClientFactory;
        _options = options;
    }

    /// <summary>
    /// Validates an external IdP URL against SSRF rules (HTTPS unless <paramref name="allowPrivateNetworks"/> is enabled,
    /// no embedded credentials, no private/reserved IPs or internal hostnames). Returns an error message or <c>null</c> if valid.
    /// </summary>
    internal static string? ValidateExternalUrl(string? url, bool allowPrivateNetworks)
    {
        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url, UriKind.Absolute, out var uri))
            return "The URL is not a valid absolute URL.";

        var isHttps = uri.Scheme == Uri.UriSchemeHttps;
        var isHttp = uri.Scheme == Uri.UriSchemeHttp;
        if (!isHttps && !(isHttp && allowPrivateNetworks))
            return "The URL must use HTTPS.";

        if (!string.IsNullOrEmpty(uri.UserInfo))
            return "URLs containing credentials are not allowed.";

        if (!allowPrivateNetworks)
        {
            var host = uri.Host.TrimStart('[').TrimEnd(']');
            if (IPAddress.TryParse(host, out var literal))
            {
                if (WebhookDeliveryEngine.IsPrivateOrReservedIp(literal))
                    return "The host is a private, loopback, link-local or reserved address and is blocked.";
            }
            else if (
                BlockedHosts.Contains(host)
                || BlockedHostSuffixes.Any(s =>
                    host.EndsWith(s, StringComparison.OrdinalIgnoreCase)
                )
                || !host.Contains('.')
            )
            {
                return "The host name refers to an internal network and is blocked.";
            }
        }

        return null;
    }

    /// <inheritdoc />
    public async Task<IdpConnectionProbeResult> GetAsync(string url, CancellationToken ct = default)
    {
        var validationError = ValidateExternalUrl(url, _options.AllowPrivateNetworks);
        if (validationError is not null || !Uri.TryCreate(url, UriKind.Absolute, out var uri))
            return IdpConnectionProbeResult.Failed(
                validationError ?? "The URL is not a valid absolute URL."
            );

        try
        {
            using var client = _httpClientFactory.CreateClient(ClientName);
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            request.Headers.Accept.ParseAdd("application/json, */*;q=0.5");
            using var response = await client.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                ct
            );

            string? body = null;
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var buffer = new MemoryStream();
            var chunk = new byte[8192];
            int read;
            while (buffer.Length < MaxBodyBytes && (read = await stream.ReadAsync(chunk, ct)) > 0)
            {
                buffer.Write(chunk, 0, read);
            }

            if (buffer.Length > 0)
                body = System.Text.Encoding.UTF8.GetString(buffer.ToArray());

            return new IdpConnectionProbeResult(true, (int)response.StatusCode, body, null);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return IdpConnectionProbeResult.Failed("The connection timed out.");
        }
        catch (Exception ex)
            when (ex
                    is HttpRequestException
                        or InvalidOperationException
                        or SocketException
                        or IOException
            )
        {
            var blocked =
                ex.Message.Contains("SSRF blocked", StringComparison.Ordinal)
                || ex.InnerException?.Message.Contains("SSRF blocked", StringComparison.Ordinal)
                    == true;
            return IdpConnectionProbeResult.Failed(
                blocked
                    ? "The host resolves to a private, loopback, link-local or reserved address and is blocked."
                    : "Could not connect to the host."
            );
        }
    }
}
