using System.Diagnostics.CodeAnalysis;

namespace Core.Application.Abstractions;

/// <summary>
/// Standardized redacted placeholder emitted for webhook secrets on non-creation read endpoints.
/// </summary>
public static class WebhookSecretMask
{
    /// <summary>
    /// Fixed 8-bullet sentinel returned on ordinary GET/PUT/toggle responses without leaking ciphertext.
    /// </summary>
    public const string RedactedSentinel = "••••••••";
}

/// <summary>
/// Provides authenticated encryption at rest and tenant-bound decryption for outbound webhook
/// signing secrets while preserving compatibility with legacy unencrypted 64-hex secrets.
/// </summary>
public interface IWebhookSecretProtector
{
    /// <summary>
    /// Encrypts <paramref name="plaintextSecret"/> into a compact envelope fitting <c>MaxLength(128)</c>.
    /// </summary>
    string Protect(string plaintextSecret, Guid? tenantId = null);

    /// <summary>
    /// Decrypts or validates <paramref name="storedSecret"/> bound to <paramref name="tenantId"/>,
    /// throwing <see cref="System.Security.Cryptography.CryptographicException"/> on tamper or mismatch.
    /// </summary>
    string Unprotect(string storedSecret, Guid? tenantId = null);

    /// <summary>
    /// Attempts to decrypt or validate <paramref name="storedSecret"/> bound to <paramref name="tenantId"/>.
    /// </summary>
    bool TryUnprotect(
        string? storedSecret,
        Guid? tenantId,
        [NotNullWhen(true)] out string? plaintextSecret
    );

    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="storedSecret"/> carries the encrypted envelope prefix.
    /// </summary>
    bool IsProtected(string? storedSecret);
}
