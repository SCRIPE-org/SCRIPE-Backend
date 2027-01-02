using System.Security.Cryptography;
using System.Text;
using Core.Application.Settings;

namespace Core.Infrastructure.Security;

/// <summary>
/// Derives and holds AES-256-GCM key material for ASP.NET Core Data Protection XML key-ring encryption.
/// </summary>
public sealed class DataProtectionKeyMaterial
{
    private const int KeyLengthBytes = 32;
    private const int MinimumRawKeyCharacters = 32;

    private static readonly byte[] HkdfSalt = Encoding.UTF8.GetBytes(
        "scripe:dataprotection:salt:v1"
    );

    private static readonly string[] PlaceholderFragments =
    [
        "your-32-character-secret-key-here",
        "change-this",
        "replace_with_",
        "scripe_dev_",
        "not_for_production",
        "change_me",
        "changeme",
        "placeholder",
    ];

    private readonly byte[] _primaryKey;
    private readonly IReadOnlyList<byte[]> _decryptionKeys;

    private DataProtectionKeyMaterial(
        string applicationName,
        byte[] primaryKey,
        IReadOnlyList<byte[]> decryptionKeys
    )
    {
        ApplicationName = applicationName;
        _primaryKey = primaryKey;
        _decryptionKeys = decryptionKeys;
    }

    /// <summary>
    /// Normalized application discriminator bound into HKDF info for domain separation.
    /// </summary>
    public string ApplicationName { get; }

    /// <summary>
    /// Total number of active and rotated keys available for XML key-ring decryption.
    /// </summary>
    public int DecryptionKeyCount => _decryptionKeys.Count;

    /// <summary>
    /// Creates and validates derived key material from Data Protection and fallback IdEncryption settings.
    /// </summary>
    public static DataProtectionKeyMaterial Create(
        DataProtectionSettings settings,
        string? fallbackIdEncryptionKey,
        bool allowNonProductionDefaults
    )
    {
        ArgumentNullException.ThrowIfNull(settings);

        var applicationName = string.IsNullOrWhiteSpace(settings.ApplicationName)
            ? "SCRIPE.Identity"
            : settings.ApplicationName.Trim();

        var hasExplicitPrimary = !string.IsNullOrWhiteSpace(settings.EncryptionKey);
        var rawPrimary = hasExplicitPrimary
            ? settings.EncryptionKey!.Trim()
            : (
                !string.IsNullOrWhiteSpace(fallbackIdEncryptionKey)
                    ? fallbackIdEncryptionKey.Trim()
                    : null
            );

        var sourceName = hasExplicitPrimary ? "DataProtection:EncryptionKey" : "IdEncryption:Key";

        byte[] primaryKey;
        if (rawPrimary is null)
        {
            if (!allowNonProductionDefaults)
            {
                throw new InvalidOperationException(
                    "DataProtection:EncryptionKey (or fallback IdEncryption:Key) is required outside Development and Testing environments."
                );
            }

            primaryKey = RandomNumberGenerator.GetBytes(KeyLengthBytes);
        }
        else
        {
            ValidateKey(
                rawPrimary,
                sourceName,
                allowNonProductionDefaults,
                enforceLength: !allowNonProductionDefaults || hasExplicitPrimary
            );
            primaryKey = DeriveKey(rawPrimary, applicationName);
        }

        var decryptionKeys = new List<byte[]> { primaryKey };
        if (settings.PreviousEncryptionKeys is { Length: > 0 })
        {
            foreach (var candidate in settings.PreviousEncryptionKeys)
            {
                if (string.IsNullOrWhiteSpace(candidate))
                    continue;

                var trimmed = candidate.Trim();
                ValidateKey(
                    trimmed,
                    "DataProtection:PreviousEncryptionKeys",
                    allowNonProductionDefaults,
                    enforceLength: true
                );
                var derived = DeriveKey(trimmed, applicationName);

                if (!ContainsKey(decryptionKeys, derived))
                    decryptionKeys.Add(derived);
                else
                    CryptographicOperations.ZeroMemory(derived);
            }
        }

        return new DataProtectionKeyMaterial(applicationName, primaryKey, decryptionKeys);
    }

    internal byte[] CopyPrimaryKey() => (byte[])_primaryKey.Clone();

    internal IReadOnlyList<byte[]> CopyDecryptionKeys()
    {
        var copies = new byte[_decryptionKeys.Count][];
        for (var i = 0; i < _decryptionKeys.Count; i++)
            copies[i] = (byte[])_decryptionKeys[i].Clone();

        return copies;
    }

    public override string ToString() =>
        $"DataProtectionKeyMaterial(Application={ApplicationName}, KeyCount={_decryptionKeys.Count})";

    private static void ValidateKey(
        string rawKey,
        string sourceName,
        bool allowNonProductionDefaults,
        bool enforceLength
    )
    {
        if (enforceLength && rawKey.Length < MinimumRawKeyCharacters)
        {
            throw new InvalidOperationException(
                $"{sourceName} must be at least {MinimumRawKeyCharacters} characters long."
            );
        }

        if (!allowNonProductionDefaults && IsKnownPlaceholderOrDevKey(rawKey))
        {
            throw new InvalidOperationException(
                $"{sourceName} uses a development or placeholder value and cannot be used outside Development and Testing environments."
            );
        }
    }

    internal static bool IsKnownPlaceholderOrDevKey(string key)
    {
        if (InternalApiKeyProvider.IsKnownDevelopmentOrPlaceholderKey(key))
            return true;

        foreach (var fragment in PlaceholderFragments)
        {
            if (key.Contains(fragment, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private static byte[] DeriveKey(string rawKey, string applicationName)
    {
        var ikm = Encoding.UTF8.GetBytes(rawKey);
        var info = Encoding.UTF8.GetBytes($"scripe:dataprotection:aes256gcm:v1:{applicationName}");
        try
        {
            return HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, KeyLengthBytes, HkdfSalt, info);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(ikm);
        }
    }

    private static bool ContainsKey(List<byte[]> existing, byte[] candidate)
    {
        foreach (var item in existing)
        {
            if (CryptographicOperations.FixedTimeEquals(item, candidate))
                return true;
        }

        return false;
    }
}
