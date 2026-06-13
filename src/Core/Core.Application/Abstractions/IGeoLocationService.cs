namespace Core.Application.Abstractions;

/// <summary>
/// Resolves an ISO 3166-1 alpha-2 country code from a client IP address using a
/// free, no-API-key IP-geolocation provider (default: https://ipwho.is), with
/// in-memory caching and graceful failure (returns null on any error).
///
/// ⚠️ UX-only — this drives the signup plan-picker currency hint. The backend
/// re-derives and validates the billing currency on every checkout, so a wrong
/// or spoofed result can never change what a customer is actually charged.
/// </summary>
public interface IGeoLocationService
{
    /// <summary>
    /// Best-effort country lookup for an IP. Returns null for private/loopback IPs,
    /// when the fallback is disabled, or on any provider error.
    /// </summary>
    Task<string?> GetCountryFromIpAsync(string? ipAddress, CancellationToken ct = default);
}
