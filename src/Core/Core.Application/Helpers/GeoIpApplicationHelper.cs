using System;
using System.Linq;
using Core.Application.Abstractions;

namespace Core.Application.Helpers;

/// <summary>
/// Application-layer utility to resolve country codes from headers and IP address,
/// decoupled from Microsoft.AspNetCore.Http (pure types only).
/// </summary>
public static class GeoIpApplicationHelper
{
    public static string? DetectCountry(
        string? cfCountryHeader,
        string? xCountryCodeHeader,
        string? debugCountryHeaderOrQuery,
        GeoIpOptions options,
        bool originVerified
    )
    {
        // 0. Debug override
        if (
            options.AllowDebugCountryOverride
            && !string.IsNullOrWhiteSpace(debugCountryHeaderOrQuery)
        )
        {
            if (IsValidCountry(debugCountryHeaderOrQuery))
                return debugCountryHeaderOrQuery.ToUpperInvariant();
        }

        // CF / proxy headers are spoofable unless the request provably came through Cloudflare.
        if (!originVerified)
            return null;

        // 1. Cloudflare edge header
        if (IsValidCountry(cfCountryHeader))
            return cfCountryHeader!.ToUpperInvariant();

        // 2. Trusted reverse-proxy header
        if (options.TrustProxyHeaders && IsValidCountry(xCountryCodeHeader))
            return xCountryCodeHeader!.ToUpperInvariant();

        return null;
    }

    private static bool IsValidCountry(string? code)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Length != 2)
            return false;
        return code.All(char.IsLetter);
    }
}
