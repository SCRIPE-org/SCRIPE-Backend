using System.Security.Cryptography;
using System.Text;
using CustomFields.Application.Abstractions;
using CustomFields.Domain.Enums;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace CustomFields.Infrastructure.Providers;

/// <summary>
/// Default in-app cryptographic key management provider backed by application configuration.
/// Supports multi-version keyrings, active key selection, and minimum decryption version revocation.
/// </summary>
public class LocalKeyManagementProvider : IKeyManagementProvider
{
    private const string DefaultDevMasterKey =
        "SCRIPE_ENTERPRISE_DEV_ENCRYPTION_MASTER_KEY_2026_32BYTES";

    private readonly IConfiguration _configuration;
    private readonly ILogger<LocalKeyManagementProvider> _logger;
    private readonly Dictionary<int, byte[]> _keyBytes = new();
    private readonly Dictionary<int, string> _catalog = new();
    private readonly int _activeKeyId;
    private readonly int _minDecryptionVersion;

    public KeyManagementProviderType ProviderType => KeyManagementProviderType.Local;

    public LocalKeyManagementProvider(
        IConfiguration configuration,
        ILogger<LocalKeyManagementProvider> logger
    )
    {
        _configuration = configuration;
        _logger = logger;

        _activeKeyId = _configuration.GetValue<int?>("CustomFields:ActiveKeyId") ?? 1;
        _minDecryptionVersion = _configuration.GetValue<int?>("CustomFields:MinDecryptionVersion")
            ?? 1;

        LoadKeyring();
    }

    private void LoadKeyring()
    {
        var keyringSection = _configuration.GetSection("CustomFields:Keyring");
        var children = keyringSection.GetChildren().ToList();

        if (children.Count > 0)
        {
            foreach (var child in children)
            {
                // Format A: Dictionary format "Keyring": { "1": "material" }
                if (
                    int.TryParse(child.Key, out var dictKeyId) && !string.IsNullOrEmpty(child.Value)
                )
                {
                    _keyBytes[dictKeyId] = NormalizeKeyMaterial(child.Value);
                    _catalog[dictKeyId] = $"Platform Key {dictKeyId}";
                    continue;
                }

                // Format B: Array of objects "Keyring": [ { "Id": 1, "Material": "...", "Status": "Active" } ]
                var idStr = child["Id"] ?? child["id"];
                var matStr = child["Material"] ?? child["material"] ?? child["Value"];
                if (int.TryParse(idStr, out var objKeyId) && !string.IsNullOrEmpty(matStr))
                {
                    _keyBytes[objKeyId] = NormalizeKeyMaterial(matStr);
                    _catalog[objKeyId] = $"Platform Key {objKeyId}";
                }
            }
        }

        // Backward compatibility fallback to single CustomFields:EncryptionKey as Key ID 1
        if (_keyBytes.Count == 0)
        {
            _keyBytes[1] = ResolveDefaultFallbackKey();
            _catalog[1] = "Platform Default Master Key";
        }

        if (!_keyBytes.ContainsKey(_activeKeyId))
        {
            _logger.LogWarning(
                "Active key ID {ActiveId} not found in keyring. Defaulting to first available key.",
                _activeKeyId
            );
        }
    }

    private static byte[] NormalizeKeyMaterial(string raw)
    {
        if (raw.StartsWith("env:", StringComparison.OrdinalIgnoreCase))
        {
            var envVar = raw[4..];
            raw = Environment.GetEnvironmentVariable(envVar) ?? string.Empty;
        }

        try
        {
            var decoded = Convert.FromBase64String(raw);
            if (decoded.Length == 32)
                return decoded;
        }
        catch (FormatException) { }

        // HKDF derive 32 bytes from passphrase
        return HKDF.DeriveKey(
            HashAlgorithmName.SHA256,
            Encoding.UTF8.GetBytes(raw),
            32,
            salt: Encoding.UTF8.GetBytes("SCRIPE:PlatformKeyring:Salt"),
            info: Encoding.UTF8.GetBytes("SCRIPE:PlatformKeyring:MasterKey")
        );
    }

    private byte[] ResolveDefaultFallbackKey()
    {
        var singleKey = _configuration["CustomFields:EncryptionKey"] ?? DefaultDevMasterKey;
        return NormalizeKeyMaterial(singleKey);
    }

    /// <summary>
    /// Resolves the 32-byte master key for the requested <paramref name="keyId"/>,
    /// falling back deterministically to the active or default keyring entry if unavailable.
    /// </summary>
    public byte[] GetMasterKey(int keyId)
    {
        if (_keyBytes.TryGetValue(keyId, out var key))
        {
            return key;
        }

        if (_keyBytes.TryGetValue(_activeKeyId, out var active))
        {
            return active;
        }

        if (_keyBytes.Count > 0)
        {
            return _keyBytes.Values.First();
        }

        _logger.LogWarning(
            "Platform master key with ID {KeyId} was not found in an empty keyring; falling back to default configured master key.",
            keyId
        );

        return ResolveDefaultFallbackKey();
    }

    public int GetActiveKeyId() => _activeKeyId;

    public int GetMinDecryptionVersion() => _minDecryptionVersion;

    public IReadOnlyDictionary<int, string> GetKeyCatalog() => _catalog;
}
