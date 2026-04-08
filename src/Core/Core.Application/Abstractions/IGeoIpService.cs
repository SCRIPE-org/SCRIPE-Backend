namespace Core.Application.Abstractions;

/// <summary>
/// GeoIP resolution service using MaxMind GeoIP2 database.
/// Resolves IP addresses to country, city, and coordinate data offline.
/// </summary>
public interface IGeoIpService
{
    /// <summary>
    /// Resolve an IP address to geographic location.
    /// Returns null if the IP cannot be resolved.
    /// </summary>
    GeoIpResult? Resolve(string ipAddress);

    /// <summary>
    /// Check if an IP address originates from a specific country.
    /// </summary>
    bool IsFromCountry(string ipAddress, string countryCode);

    /// <summary>
    /// Get the country code for an IP address.
    /// Returns null if resolution fails.
    /// </summary>
    string? GetCountryCode(string ipAddress);
}

/// <summary>
/// GeoIP resolution result containing location data.
/// </summary>
public sealed record GeoIpResult(
    string CountryCode,
    string? CountryName,
    string? City,
    double? Latitude,
    double? Longitude,
    string? Continent,
    string? TimeZone
);
