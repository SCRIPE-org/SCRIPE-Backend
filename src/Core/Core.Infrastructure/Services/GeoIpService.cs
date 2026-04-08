using System.Net;
using Core.Application.Abstractions;
using MaxMind.GeoIP2;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Core.Infrastructure.Services;

/// <summary>
/// Offline GeoIP resolution using MaxMind GeoIP2 City database.
/// The database file (GeoLite2-City.mmdb) must be downloaded from MaxMind
/// and placed at the configured path.
///
/// Free tier: GeoLite2 (updated weekly, sufficient for most use cases).
/// Paid tier: GeoIP2 (updated daily, higher accuracy).
/// </summary>
public sealed class GeoIpService : IGeoIpService, IDisposable
{
    private readonly ILogger<GeoIpService> _logger;
    private readonly DatabaseReader? _reader;

    public GeoIpService(
        IOptions<GeoIpOptions> options,
        ILogger<GeoIpService> logger
    )
    {
        _logger = logger;
        var dbPath = options.Value.DatabasePath;

        if (!string.IsNullOrWhiteSpace(dbPath) && File.Exists(dbPath))
        {
            try
            {
                _reader = new DatabaseReader(dbPath);
                _logger.LogInformation("[GeoIP] Loaded MaxMind database from {Path}", dbPath);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[GeoIP] Failed to load MaxMind database from {Path}. GeoIP resolution disabled.", dbPath);
                _reader = null;
            }
        }
        else
        {
            _logger.LogWarning(
                "[GeoIP] Database not found at '{Path}'. GeoIP resolution disabled. "
                + "Download GeoLite2-City.mmdb from https://dev.maxmind.com/geoip/geolite2-free-geolocation-data",
                dbPath ?? "(not configured)"
            );
        }
    }

    public GeoIpResult? Resolve(string ipAddress)
    {
        if (_reader == null || string.IsNullOrWhiteSpace(ipAddress))
            return null;

        // Skip private/loopback IPs
        if (!IPAddress.TryParse(ipAddress, out var ip) || IsPrivateIp(ip))
            return null;

        try
        {
            if (_reader.TryCity(ip, out var response) && response != null)
            {
                return new GeoIpResult(
                    CountryCode: response.Country.IsoCode ?? "XX",
                    CountryName: response.Country.Name,
                    City: response.City.Name,
                    Latitude: response.Location.Latitude,
                    Longitude: response.Location.Longitude,
                    Continent: response.Continent.Name,
                    TimeZone: response.Location.TimeZone
                );
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "[GeoIP] Failed to resolve IP {Ip}", ipAddress);
        }

        return null;
    }

    public bool IsFromCountry(string ipAddress, string countryCode)
    {
        var result = Resolve(ipAddress);
        return result != null &&
               string.Equals(result.CountryCode, countryCode, StringComparison.OrdinalIgnoreCase);
    }

    public string? GetCountryCode(string ipAddress)
    {
        return Resolve(ipAddress)?.CountryCode;
    }

    private static bool IsPrivateIp(IPAddress ip)
    {
        var bytes = ip.GetAddressBytes();
        return bytes.Length == 4 && (
            bytes[0] == 10 ||
            (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31) ||
            (bytes[0] == 192 && bytes[1] == 168) ||
            bytes[0] == 127
        );
    }

    public void Dispose()
    {
        _reader?.Dispose();
    }
}

/// <summary>
/// Configuration options for GeoIP resolution.
/// </summary>
public sealed class GeoIpOptions
{
    public const string SectionName = "GeoIp";

    /// <summary>
    /// Path to the MaxMind GeoLite2 or GeoIP2 City database (.mmdb file).
    /// </summary>
    public string? DatabasePath { get; set; } = "GeoLite2-City.mmdb";

    /// <summary>
    /// MaxMind license key for automatic database updates (optional).
    /// </summary>
    public string? LicenseKey { get; set; }

    /// <summary>
    /// How often to check for database updates (days).
    /// </summary>
    public int UpdateIntervalDays { get; set; } = 7;
}
