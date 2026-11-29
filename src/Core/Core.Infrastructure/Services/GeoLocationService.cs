using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.Json.Serialization;
using Core.Application.Abstractions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Core.Infrastructure.Services;

/// <summary>
/// Free, no-API-key IP-geolocation lookup (default provider: https://ipwho.is).
/// Caches per-IP results (IP→country is stable) and a short negative cache to avoid
/// hammering the free endpoint. Every failure path degrades gracefully to null,
/// so the caller simply falls back to USD — geo detection never blocks signup.
///
/// Security: this is a UX hint only. The billing currency is always re-derived
/// server-side at checkout (see RegisterSelfServiceSagaHandler / ChangePlan).
/// </summary>
public sealed class GeoLocationService : IGeoLocationService
{
    private readonly HttpClient _httpClient;
    private readonly IMemoryCache _cache;
    private readonly ILogger<GeoLocationService> _logger;
    private readonly GeoIpOptions _options;

    private const string CacheKeyPrefix = "geoip_country_";
    private static readonly TimeSpan NegativeCacheDuration = TimeSpan.FromMinutes(30);

    public GeoLocationService(
        HttpClient httpClient,
        IMemoryCache cache,
        ILogger<GeoLocationService> logger,
        IOptions<GeoIpOptions> options
    )
    {
        _httpClient = httpClient;
        _cache = cache;
        _logger = logger;
        _options = options.Value;
    }

    public async Task<string?> GetCountryFromIpAsync(
        string? ipAddress,
        CancellationToken ct = default
    )
    {
        if (!_options.EnableIpApiFallback)
            return null;

        if (string.IsNullOrWhiteSpace(ipAddress) || !IPAddress.TryParse(ipAddress, out var ip))
            return null;

        // Private / loopback / link-local IPs can't be geolocated — skip the call entirely.
        if (IsNonRoutable(ip))
            return null;

        var cacheKey = $"{CacheKeyPrefix}{ipAddress}";
        if (_cache.TryGetValue(cacheKey, out string? cached))
            return cached; // may be null (negative cache) — intentional

        try
        {
            var url = $"{_options.IpApiProviderUrl.TrimEnd('/')}/{ipAddress}";
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            // Some free providers reject blank user agents.
            request.Headers.UserAgent.ParseAdd("SCRIPE/1.0 (+signup-pricing-geo)");

            // Honor the configurable per-request timeout (linked to the caller's token).
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(
                TimeSpan.FromSeconds(Math.Max(1, _options.RequestTimeoutSeconds))
            );

            var response = await _httpClient.SendAsync(request, timeoutCts.Token);
            if (response.IsSuccessStatusCode)
            {
                var json = await response.Content.ReadAsStringAsync(ct);
                var data = JsonSerializer.Deserialize<IpGeoResponse>(
                    json,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true }
                );

                if (data is { Success: true } && !string.IsNullOrWhiteSpace(data.CountryCode))
                {
                    var code = data.CountryCode.Trim().ToUpperInvariant();
                    _cache.Set(
                        cacheKey,
                        code,
                        TimeSpan.FromHours(Math.Max(1, _options.CacheHours))
                    );
                    _logger.LogDebug(
                        "GeoIP resolved country {Country} via {Provider}",
                        code,
                        _options.IpApiProviderUrl
                    );
                    return code;
                }

                _logger.LogDebug("GeoIP provider returned no usable country for the request");
            }
            else
            {
                _logger.LogWarning("GeoIP provider returned {StatusCode}", response.StatusCode);
            }
        }
        catch (Exception ex)
        {
            // UX-only — never surface; just fall back to USD.
            _logger.LogWarning(
                "GeoIP lookup failed ({Reason}); falling back to default currency",
                ex.Message
            );
        }

        // Negative cache so a flaky/blocked provider doesn't get hit on every request.
        _cache.Set(cacheKey, (string?)null, NegativeCacheDuration);
        return null;
    }

    /// <summary>True for loopback, private (RFC 1918 / ULA), and link-local addresses.</summary>
    private static bool IsNonRoutable(IPAddress ip)
    {
        if (IPAddress.IsLoopback(ip))
            return true;

        if (ip.AddressFamily == AddressFamily.InterNetwork)
        {
            var b = ip.GetAddressBytes();
            return b[0] == 10 // 10.0.0.0/8
                || (b[0] == 172 && b[1] >= 16 && b[1] <= 31) // 172.16.0.0/12
                || (b[0] == 192 && b[1] == 168) // 192.168.0.0/16
                || (b[0] == 169 && b[1] == 254) // 169.254.0.0/16 link-local
                || b[0] == 0; // 0.0.0.0/8
        }

        if (ip.AddressFamily == AddressFamily.InterNetworkV6)
            return ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || ip.IsIPv6UniqueLocal;

        return false;
    }

    private sealed class IpGeoResponse
    {
        [JsonPropertyName("success")]
        public bool Success { get; set; }

        // ipwho.is / ipapi.co / freeipapi all expose the country code under "country_code".
        [JsonPropertyName("country_code")]
        public string? CountryCode { get; set; }
    }
}
