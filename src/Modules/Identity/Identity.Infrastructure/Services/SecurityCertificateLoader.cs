using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Loads the persistent X.509 certificates used for OpenIddict token signing/encryption and SAML IdP/SP signing.
/// Production is fail-closed: a missing certificate is a configuration error with an explicit message, never a
/// silently generated ephemeral key (which would invalidate every token and assertion on restart).
/// Development / Testing fall back to a cached in-memory self-signed certificate.
/// </summary>
public static class SecurityCertificateLoader
{
    /// <summary>Config key: Base64 PKCS#12 (PFX) used for signing (OpenIddict + SAML).</summary>
    public const string SigningPfxKey = "Security:SigningCertificatePfxBase64";

    /// <summary>Config key: password protecting the signing PFX.</summary>
    public const string SigningPasswordKey = "Security:SigningCertificatePassword";

    /// <summary>Config key: Base64 PKCS#12 (PFX) used for OpenIddict token encryption.</summary>
    public const string EncryptionPfxKey = "Security:EncryptionCertificatePfxBase64";

    /// <summary>Config key: password protecting the encryption PFX (falls back to the signing password).</summary>
    public const string EncryptionPasswordKey = "Security:EncryptionCertificatePassword";

    private static readonly Lazy<X509Certificate2> DevSamlCertificate = new(() =>
        CreateSelfSigned("CN=SCRIPE Development SAML Signing")
    );

    /// <summary>
    /// Returns <c>true</c> for environments allowed to use generated development certificates.
    /// </summary>
    public static bool IsDevelopmentLike(IHostEnvironment environment) =>
        environment.IsDevelopment() || environment.IsEnvironment("Testing");

    /// <summary>
    /// Loads a PFX from Base64 configuration, or returns <c>null</c> when the key is not configured.
    /// </summary>
    /// <exception cref="InvalidOperationException">The configured value is not a valid Base64 PKCS#12 blob.</exception>
    public static X509Certificate2? TryLoad(
        IConfiguration configuration,
        string pfxKey,
        string passwordKey,
        string? fallbackPasswordKey = null
    )
    {
        var base64 = configuration[pfxKey];
        if (string.IsNullOrWhiteSpace(base64))
            return null;

        var password =
            configuration[passwordKey]
            ?? (fallbackPasswordKey is null ? null : configuration[fallbackPasswordKey]);

        try
        {
            return X509CertificateLoader.LoadPkcs12(
                Convert.FromBase64String(base64.Trim()),
                password,
                X509KeyStorageFlags.EphemeralKeySet
            );
        }
        catch (Exception ex) when (ex is FormatException or CryptographicException)
        {
            throw new InvalidOperationException(
                $"Configuration '{pfxKey}' is not a valid Base64-encoded PKCS#12 certificate "
                    + $"(or '{passwordKey}' is wrong).",
                ex
            );
        }
    }

    /// <summary>
    /// Returns the persistent SAML signing certificate (<see cref="SigningPfxKey"/>); Development / Testing fall back
    /// to a cached self-signed certificate; any other environment without configuration throws.
    /// </summary>
    /// <exception cref="InvalidOperationException">Non-development environment without a configured certificate.</exception>
    public static X509Certificate2 GetSamlSigningCertificate(
        IConfiguration configuration,
        IHostEnvironment environment
    )
    {
        var configured = TryLoad(configuration, SigningPfxKey, SigningPasswordKey);
        if (configured is not null)
            return configured;

        if (IsDevelopmentLike(environment))
            return DevSamlCertificate.Value;

        throw new InvalidOperationException(
            $"SAML signing certificate is not configured. Set '{SigningPfxKey}' (Base64 PFX) and "
                + $"'{SigningPasswordKey}' for the {environment.EnvironmentName} environment."
        );
    }

    /// <summary>
    /// Returns the configured SP signing certificate used to sign SAML AuthnRequests, or <c>null</c> when none is
    /// configured (requests are then sent unsigned, which is valid for most IdPs).
    /// </summary>
    public static X509Certificate2? TryGetConfiguredSigningCertificate(
        IConfiguration configuration
    ) => TryLoad(configuration, SigningPfxKey, SigningPasswordKey);

    /// <summary>Creates a self-signed RSA-2048 certificate valid for two years.</summary>
    public static X509Certificate2 CreateSelfSigned(string subjectName)
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest(
            subjectName,
            rsa,
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1
        );
        request.CertificateExtensions.Add(
            new X509KeyUsageExtension(
                X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment,
                critical: true
            )
        );
        var now = DateTimeOffset.UtcNow;
        using var generated = request.CreateSelfSigned(now.AddMinutes(-5), now.AddYears(2));
        // Re-import so the private key is usable for signing on every platform.
        return X509CertificateLoader.LoadPkcs12(
            generated.Export(X509ContentType.Pfx),
            null,
            X509KeyStorageFlags.EphemeralKeySet | X509KeyStorageFlags.Exportable
        );
    }
}
