using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Core.Application.Abstractions;
using Core.Application.Features.Webhooks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace Core.Infrastructure.Security;

/// <summary>
/// AES-256-GCM envelope protector for outbound webhook HMAC secrets.
/// <para>
/// A 64-character hex signing secret (32 raw bytes) encrypts to:
/// <c>"enc:" + Base64([1B version=0x01][12B random nonce][16B GCM tag][32B ciphertext] = 61B)</c>,
/// totaling 88 characters and fitting comfortably within <c>WebhookSubscriptionConfiguration</c>
/// <c>MaxLength(128)</c>. Master keys derive a domain-separated 256-bit subkey via HKDF-SHA256
/// (<c>"SCRIPE.WebhookSecret.v1"</c>) with tenant-bound AAD to reject cross-tenant ciphertext swaps.
/// </para>
/// </summary>
public sealed class AesGcmWebhookSecretProtector : IWebhookSecretProtector
{
    internal const string EncryptedPrefix = "enc:";
    private const byte VersionRawHex32 = 0x01;
    private const byte VersionUtf8 = 0x02;
    private const byte VersionPrefixedHex32 = 0x03;
    private const int NonceSizeBytes = 12;
    private const int TagSizeBytes = 16;
    private const int RawSecretByteLength = 32;
    private const int LegacyHexLength = 64;
    private const int MaxUtf8SecretBytes = 60;
    private const int MinimumKeyLengthChars = 32;

    private static readonly byte[] HkdfInfo = Encoding.UTF8.GetBytes("SCRIPE.WebhookSecret.v1");

    private readonly IConfiguration? _configuration;
    private readonly IHostEnvironment? _environment;
    private readonly DataProtectionKeyMaterial? _keyMaterial;
    private readonly Lazy<byte[]> _ephemeralDevKey = new(
        static () => RandomNumberGenerator.GetBytes(RawSecretByteLength),
        LazyThreadSafetyMode.ExecutionAndPublication
    );

    /// <summary>
    /// Initializes an <see cref="AesGcmWebhookSecretProtector"/> bound to platform configuration and environment.
    /// </summary>
    public AesGcmWebhookSecretProtector(
        IConfiguration? configuration = null,
        IHostEnvironment? environment = null,
        DataProtectionKeyMaterial? keyMaterial = null
    )
    {
        _configuration = configuration;
        _environment = environment;
        _keyMaterial = keyMaterial;
    }

    /// <inheritdoc />
    public bool IsProtected(string? storedSecret) =>
        !string.IsNullOrEmpty(storedSecret)
        && storedSecret.StartsWith(EncryptedPrefix, StringComparison.Ordinal);

    /// <summary>
    /// Validates that non-development environments have strong cryptographic key material configured.
    /// </summary>
    public void ValidateConfiguration()
    {
        var keys = ResolveDerivedEncryptionKeys();
        foreach (var key in keys)
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }

    /// <inheritdoc />
    public string Protect(string plaintextSecret, Guid? tenantId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(plaintextSecret);

        byte version;
        byte[] plainBytes;
        if (IsSixtyFourCharHex(plaintextSecret))
        {
            version = VersionRawHex32;
            plainBytes = Convert.FromHexString(plaintextSecret);
        }
        else if (IsPrefixedSixtyFourCharHex(plaintextSecret, out var hexSuffix))
        {
            version = VersionPrefixedHex32;
            plainBytes = Convert.FromHexString(hexSuffix);
        }
        else
        {
            var encodedLength = Encoding.UTF8.GetByteCount(plaintextSecret);
            if (encodedLength > MaxUtf8SecretBytes)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(plaintextSecret),
                    encodedLength,
                    $"Webhook signing secret cannot exceed {MaxUtf8SecretBytes} UTF-8 bytes or {LegacyHexLength} hex characters."
                );
            }

            version = VersionUtf8;
            plainBytes = Encoding.UTF8.GetBytes(plaintextSecret);
        }

        var keys = ResolveDerivedEncryptionKeys();
        var primaryKey = keys[0];
        var envelope = new byte[1 + NonceSizeBytes + TagSizeBytes + plainBytes.Length];
        envelope[0] = version;

        var nonceSpan = envelope.AsSpan(1, NonceSizeBytes);
        var tagSpan = envelope.AsSpan(1 + NonceSizeBytes, TagSizeBytes);
        var cipherSpan = envelope.AsSpan(1 + NonceSizeBytes + TagSizeBytes, plainBytes.Length);
        RandomNumberGenerator.Fill(nonceSpan);

        var aad = BuildAssociatedData(tenantId);

        try
        {
            using var aes = new AesGcm(primaryKey, TagSizeBytes);
            aes.Encrypt(nonceSpan, plainBytes, cipherSpan, tagSpan, aad);
            return string.Concat(EncryptedPrefix, Convert.ToBase64String(envelope));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plainBytes);
            foreach (var key in keys)
            {
                CryptographicOperations.ZeroMemory(key);
            }
        }
    }

    /// <inheritdoc />
    public string Unprotect(string storedSecret, Guid? tenantId = null)
    {
        if (!TryUnprotect(storedSecret, tenantId, out var plaintextSecret))
        {
            throw new CryptographicException(
                "Unable to verify or decrypt stored webhook signing secret."
            );
        }

        return plaintextSecret;
    }

    /// <inheritdoc />
    public bool TryUnprotect(
        string? storedSecret,
        Guid? tenantId,
        [NotNullWhen(true)] out string? plaintextSecret
    )
    {
        plaintextSecret = null;
        if (string.IsNullOrWhiteSpace(storedSecret))
        {
            return false;
        }

        if (!IsProtected(storedSecret))
        {
            // Legacy plaintext compatibility is restricted strictly to raw 64-character hex secrets
            // written prior to at-rest encryption rollout.
            if (IsSixtyFourCharHex(storedSecret))
            {
                plaintextSecret = storedSecret.ToLowerInvariant();
                return true;
            }

            return false;
        }

        byte[] envelope;
        try
        {
            envelope = Convert.FromBase64String(storedSecret[EncryptedPrefix.Length..]);
        }
        catch (FormatException)
        {
            return false;
        }

        const int headerSize = 1 + NonceSizeBytes + TagSizeBytes;
        if (envelope.Length <= headerSize)
        {
            return false;
        }

        var version = envelope[0];
        var cipherLen = envelope.Length - headerSize;
        if (
            (
                (version == VersionRawHex32 || version == VersionPrefixedHex32)
                && cipherLen != RawSecretByteLength
            )
            || (version == VersionUtf8 && cipherLen > MaxUtf8SecretBytes)
            || (
                version != VersionRawHex32
                && version != VersionPrefixedHex32
                && version != VersionUtf8
            )
        )
        {
            return false;
        }

        var nonceSpan = envelope.AsSpan(1, NonceSizeBytes);
        var tagSpan = envelope.AsSpan(1 + NonceSizeBytes, TagSizeBytes);
        var cipherSpan = envelope.AsSpan(headerSize, cipherLen);
        var plainBytes = new byte[cipherLen];
        var aad = BuildAssociatedData(tenantId);

        var keys = ResolveDerivedEncryptionKeys();
        try
        {
            foreach (var key in keys)
            {
                try
                {
                    using var aes = new AesGcm(key, TagSizeBytes);
                    aes.Decrypt(nonceSpan, cipherSpan, tagSpan, plainBytes, aad);

                    plaintextSecret = version switch
                    {
                        VersionRawHex32 => Convert.ToHexStringLower(plainBytes),
                        VersionPrefixedHex32 => string.Concat(
                            WebhookSubscriptionPolicy.SigningSecretPrefix,
                            Convert.ToHexStringLower(plainBytes)
                        ),
                        _ => Encoding.UTF8.GetString(plainBytes),
                    };
                    return true;
                }
                catch (CryptographicException)
                {
                    CryptographicOperations.ZeroMemory(plainBytes);
                }
            }

            return false;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plainBytes);
            foreach (var key in keys)
            {
                CryptographicOperations.ZeroMemory(key);
            }
        }
    }

    private List<byte[]> ResolveDerivedEncryptionKeys()
    {
        var enforceStrictKey = IsStrictEnvironment();
        var derivedKeys = new List<byte[]>();

        var explicitWebhookKey = ResolveConfiguredSecretString("Webhooks:SecretEncryptionKey");
        if (!string.IsNullOrWhiteSpace(explicitWebhookKey))
        {
            TryAddConfiguredDerivedKey(
                derivedKeys,
                explicitWebhookKey,
                enforceStrictKey,
                "Webhooks:SecretEncryptionKey"
            );
            AddConfiguredKeyList(
                derivedKeys,
                "Webhooks:PreviousSecretEncryptionKeys",
                enforceStrictKey
            );
        }

        if (_keyMaterial is not null)
        {
            // Derive consistently from DataProtectionKeyMaterial (index 0 = active key, 1..N = rotated previous keys)
            // without mixing raw DataProtection:EncryptionKey UTF-8 ahead of it.
            var rawMaterialKeys = _keyMaterial.CopyDecryptionKeys();
            try
            {
                foreach (var materialKey in rawMaterialKeys)
                {
                    derivedKeys.Add(DeriveSubkey(materialKey));
                }
            }
            finally
            {
                foreach (var materialKey in rawMaterialKeys)
                {
                    CryptographicOperations.ZeroMemory(materialKey);
                }
            }
        }

        if (string.IsNullOrWhiteSpace(explicitWebhookKey))
        {
            if (_keyMaterial is null)
            {
                var dataProtectionKey = ResolveConfiguredSecretString(
                    "DataProtection:EncryptionKey"
                );
                if (!string.IsNullOrWhiteSpace(dataProtectionKey))
                {
                    TryAddConfiguredDerivedKey(
                        derivedKeys,
                        dataProtectionKey,
                        enforceStrictKey,
                        "DataProtection:EncryptionKey"
                    );
                    AddConfiguredKeyList(
                        derivedKeys,
                        "DataProtection:PreviousEncryptionKeys",
                        enforceStrictKey
                    );
                }
                else
                {
                    var fallbackIdKey =
                        ResolveConfiguredSecretString("IdEncryption:Key")
                        ?? ResolveConfiguredSecretString("IdEncryption:SecretKey");
                    if (!string.IsNullOrWhiteSpace(fallbackIdKey))
                    {
                        TryAddConfiguredDerivedKey(
                            derivedKeys,
                            fallbackIdKey,
                            enforceStrictKey,
                            "IdEncryption:Key"
                        );
                    }
                }
            }

            // Keep active _keyMaterial and DataProtection/IdEncryption keys ahead of previous webhook keys.
            AddConfiguredKeyList(
                derivedKeys,
                "Webhooks:PreviousSecretEncryptionKeys",
                enforceStrictKey
            );
        }

        if (derivedKeys.Count > 0)
        {
            return derivedKeys;
        }

        if (enforceStrictKey)
        {
            throw new InvalidOperationException(
                "Webhook secret encryption key is not configured. Configure Webhooks:SecretEncryptionKey, IdEncryption:Key, or DataProtection:EncryptionKey."
            );
        }

        derivedKeys.Add(DeriveSubkey(_ephemeralDevKey.Value));
        return derivedKeys;
    }

    private string? ResolveConfiguredSecretString(string keyPath)
    {
        if (_configuration is null)
        {
            return null;
        }

        var candidate = _configuration[keyPath];
        return string.IsNullOrWhiteSpace(candidate) ? null : candidate;
    }

    private void AddConfiguredKeyList(
        List<byte[]> derivedKeys,
        string sectionPath,
        bool enforceStrictKey
    )
    {
        if (_configuration is null)
        {
            return;
        }

        var section = _configuration.GetSection(sectionPath);
        foreach (var child in section.GetChildren())
        {
            if (!string.IsNullOrWhiteSpace(child.Value))
            {
                TryAddConfiguredDerivedKey(derivedKeys, child.Value, enforceStrictKey, sectionPath);
            }
        }

        if (!string.IsNullOrWhiteSpace(section.Value))
        {
            foreach (
                var entry in section.Value.Split(
                    ',',
                    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                )
            )
            {
                TryAddConfiguredDerivedKey(derivedKeys, entry, enforceStrictKey, sectionPath);
            }
        }
    }

    private static void TryAddConfiguredDerivedKey(
        List<byte[]> derivedKeys,
        string rawKey,
        bool enforceStrictKey,
        string sourceName
    )
    {
        var trimmed = rawKey.Trim();
        if (enforceStrictKey && IsWeakOrPlaceholderKey(trimmed))
        {
            throw new InvalidOperationException(
                $"{sourceName} requires a strong non-placeholder key of at least {MinimumKeyLengthChars} characters outside Development and Testing environments."
            );
        }

        if (trimmed.Length < MinimumKeyLengthChars)
        {
            return;
        }

        var utf8Bytes = Encoding.UTF8.GetBytes(trimmed);
        try
        {
            derivedKeys.Add(DeriveSubkey(utf8Bytes));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(utf8Bytes);
        }
    }

    private bool IsStrictEnvironment()
    {
        if (_environment is not null)
        {
            return !_environment.IsDevelopment() && !_environment.IsEnvironment("Testing");
        }

        var envName =
            Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
            ?? Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT");
        return !string.IsNullOrWhiteSpace(envName)
            && !envName.Equals("Development", StringComparison.OrdinalIgnoreCase)
            && !envName.Equals("Testing", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsWeakOrPlaceholderKey(string key)
    {
        var trimmed = key.Trim();
        return trimmed.Length < MinimumKeyLengthChars
            || DataProtectionKeyMaterial.IsKnownPlaceholderOrDevKey(trimmed);
    }

    private static byte[] DeriveSubkey(ReadOnlySpan<byte> masterBytes)
    {
        var output = new byte[RawSecretByteLength];
        HKDF.DeriveKey(
            HashAlgorithmName.SHA256,
            masterBytes,
            output,
            salt: default,
            info: HkdfInfo
        );
        return output;
    }

    private static byte[] BuildAssociatedData(Guid? tenantId) =>
        Encoding.UTF8.GetBytes(
            $"SCRIPE.WebhookSecret.v1:{tenantId?.ToString("N", CultureInfo.InvariantCulture) ?? "platform"}"
        );

    internal static bool IsSixtyFourCharHex(string value)
    {
        if (value.Length != LegacyHexLength)
        {
            return false;
        }

        foreach (var ch in value)
        {
            if (!char.IsAsciiHexDigit(ch))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsPrefixedSixtyFourCharHex(string value, out string hexSuffix)
    {
        const string prefix = WebhookSubscriptionPolicy.SigningSecretPrefix;
        if (
            value.Length == prefix.Length + LegacyHexLength
            && value.StartsWith(prefix, StringComparison.Ordinal)
        )
        {
            var suffix = value[prefix.Length..];
            if (IsSixtyFourCharHex(suffix))
            {
                hexSuffix = suffix;
                return true;
            }
        }

        hexSuffix = string.Empty;
        return false;
    }
}
