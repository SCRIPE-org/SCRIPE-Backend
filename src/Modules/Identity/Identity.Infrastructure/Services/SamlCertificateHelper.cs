using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace Identity.Infrastructure.Services;

/// <summary>
/// SAML-specific certificate helpers on top of <see cref="SecurityCertificateLoader"/>: tolerant PEM / Base64 parsing of the
/// external contact's public certificate, and per-process caching of the configured signing PFX (so the PKCS#12 bundle is
/// not re-parsed on every SSO request).
/// </summary>
public static class SamlCertificateHelper
{
    private static readonly ConcurrentDictionary<string, X509Certificate2> SigningCache = new();

    private static readonly Regex PemBlock = new(
        @"-----BEGIN [^-]+-----(?<body>.*?)-----END [^-]+-----",
        RegexOptions.Singleline | RegexOptions.Compiled,
        TimeSpan.FromSeconds(1)
    );

    /// <summary>
    /// Removes PEM armour (<c>-----BEGIN ...-----</c> / <c>-----END ...-----</c>) and every whitespace character, returning
    /// the bare Base64 payload of the first PEM block (or of the whole value when there is no armour).
    /// </summary>
    public static string StripPem(string value)
    {
        string body;
        try
        {
            var match = PemBlock.Match(value);
            body = match.Success ? match.Groups["body"].Value : value;
        }
        catch (RegexMatchTimeoutException)
        {
            body = value;
        }

        var builder = new StringBuilder(body.Length);
        foreach (var ch in body)
        {
            if (!char.IsWhiteSpace(ch))
                builder.Append(ch);
        }

        return builder.ToString();
    }

    /// <summary>
    /// Parses an external contact's public X.509 certificate supplied as PEM (with or without headers / line breaks) or raw
    /// Base64 DER. Empty, whitespace-only or malformed input returns <c>false</c> – callers must reject, never fall back to
    /// unsigned processing.
    /// </summary>
    public static bool TryLoadPublicCertificate(
        string? pemOrBase64,
        out X509Certificate2? certificate
    )
    {
        certificate = null;
        if (string.IsNullOrWhiteSpace(pemOrBase64))
            return false;

        var cleaned = StripPem(pemOrBase64);
        if (cleaned.Length == 0)
            return false;

        try
        {
            certificate = X509CertificateLoader.LoadCertificate(Convert.FromBase64String(cleaned));
            return true;
        }
        catch (Exception ex) when (ex is FormatException or CryptographicException)
        {
            return false;
        }
    }

    /// <summary>
    /// Returns the configured SP signing certificate (cached), or <c>null</c> when none is configured.
    /// </summary>
    /// <exception cref="InvalidOperationException">A value is configured but is not a valid PKCS#12 bundle.</exception>
    public static X509Certificate2? GetConfiguredSpSigningCertificate(IConfiguration configuration)
    {
        var pfx = configuration[SecurityCertificateLoader.SigningPfxKey];
        if (string.IsNullOrWhiteSpace(pfx))
            return null;

        var cacheKey = pfx + "\0" + configuration[SecurityCertificateLoader.SigningPasswordKey];
        if (SigningCache.TryGetValue(cacheKey, out var cached))
            return cached;

        var loaded = SecurityCertificateLoader.TryGetConfiguredSigningCertificate(configuration);
        return loaded is null ? null : SigningCache.GetOrAdd(cacheKey, loaded);
    }

    /// <summary>
    /// Returns the certificate SCRIPE signs SAML IdP assertions with: the configured PFX (cached), the Development-only
    /// self-signed fallback, or an <see cref="InvalidOperationException"/> with a clear configuration message.
    /// </summary>
    public static X509Certificate2 GetIdpSigningCertificate(
        IConfiguration configuration,
        IHostEnvironment environment
    ) =>
        GetConfiguredSpSigningCertificate(configuration)
        ?? SecurityCertificateLoader.GetSamlSigningCertificate(configuration, environment);
}
