using System.Security.Cryptography;
using System.Text;
using CustomFields.Application.Abstractions;
using CustomFields.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace CustomFields.Infrastructure.Services;

/// <summary>
/// Enterprise authenticated envelope encryption service (AES-256-GCM + HKDF).
/// Enforces binary framing v2, cryptographic AAD binding, multi-tenant BYOK derivation,
/// and graceful fallback for legacy v1 and plaintext strings.
/// </summary>
public sealed partial class FieldEncryptionService : IFieldEncryptionService
{
    private readonly IKeyManagementProvider _keyProvider;
    private readonly ILogger<FieldEncryptionService> _logger;
    private readonly byte[] _legacyDerivedKey;

    public FieldEncryptionService(
        IKeyManagementProvider keyProvider,
        ILogger<FieldEncryptionService> logger)
    {
        _keyProvider = keyProvider;
        _logger = logger;

        // Legacy v1 key derivation for backward-compatible decryption of pre-v2 data
        var primaryKey = _keyProvider.GetMasterKey(1);
        _legacyDerivedKey = HKDF.DeriveKey(
            HashAlgorithmName.SHA256,
            primaryKey,
            32,
            info: Encoding.UTF8.GetBytes("SCRIPE:CustomFields:DataAtRest:v1"));
    }

    public bool IsEncrypted(string? value) => DetectFormat(value) != EncryptionPayloadFormat.Plaintext;

    public EncryptionPayloadFormat DetectFormat(string? value)
    {
        if (string.IsNullOrEmpty(value)) return EncryptionPayloadFormat.Plaintext;
        if (value.StartsWith(LegacyV1Prefix, StringComparison.Ordinal)) return EncryptionPayloadFormat.LegacyV1Text;

        try
        {
            var bytes = Convert.FromBase64String(value);
            if (bytes.Length >= HeaderSize && bytes[0] == MagicByteV2)
            {
                return EncryptionPayloadFormat.EnvelopeV2Binary;
            }
        }
        catch (FormatException) { }

        return EncryptionPayloadFormat.Plaintext;
    }

    public string Encrypt(
        string plainText,
        Guid tenantId,
        string tenantCode,
        Guid entityId,
        Guid fieldDefinitionId,
        int? tenantVersion = null,
        string? customTenantSecret = null)
    {
        if (string.IsNullOrEmpty(plainText) || IsEncrypted(plainText)) return plainText;

        var platformKeyId = (uint)_keyProvider.GetActiveKeyId();
        var tVersion = (ushort)(tenantVersion ?? 1);

        var fieldKey = DeriveFieldKey((int)platformKeyId, tVersion, tenantCode, fieldDefinitionId, customTenantSecret);
        var aad = BuildAad(tenantId, entityId, fieldDefinitionId);

        var plainBytes = Encoding.UTF8.GetBytes(plainText);
        var nonce = new byte[NonceSize];
        RandomNumberGenerator.Fill(nonce);

        var cipherBytes = new byte[plainBytes.Length];
        var tag = new byte[TagSize];

        using (var aesGcm = new AesGcm(fieldKey, TagSize))
        {
            aesGcm.Encrypt(nonce, plainBytes, cipherBytes, tag, aad);
        }

        var payload = PackV2Envelope(platformKeyId, tVersion, nonce, tag, cipherBytes);
        return Convert.ToBase64String(payload);
    }

    public string Decrypt(
        string cipherText,
        Guid tenantId,
        string tenantCode,
        Guid entityId,
        Guid fieldDefinitionId,
        string? customTenantSecret = null)
    {
        var format = DetectFormat(cipherText);
        if (format == EncryptionPayloadFormat.Plaintext) return cipherText;
        if (format == EncryptionPayloadFormat.LegacyV1Text) return DecryptLegacyV1(cipherText);

        try
        {
            var payload = Convert.FromBase64String(cipherText);
            if (!TryUnpackV2Envelope(payload, out var platformKeyId, out var tenantVer, out var nonce, out var tag, out var cipherBytes))
            {
                _logger.LogWarning("Malformed v2 envelope payload for entity {EntityId}.", entityId);
                return cipherText;
            }

            var minVer = _keyProvider.GetMinDecryptionVersion();
            if (platformKeyId < minVer)
            {
                _logger.LogError("Platform key ID {KeyId} is below minimum allowed version {MinVer}. Key is decommissioned.", platformKeyId, minVer);
                return "[KEY_DECOMMISSIONED]";
            }

            var fieldKey = DeriveFieldKey((int)platformKeyId, tenantVer, tenantCode, fieldDefinitionId, customTenantSecret);
            var aad = BuildAad(tenantId, entityId, fieldDefinitionId);

            var plainBytes = new byte[cipherBytes.Length];
            using (var aesGcm = new AesGcm(fieldKey, TagSize))
            {
                aesGcm.Decrypt(nonce, cipherBytes, tag, plainBytes, aad);
            }

            return Encoding.UTF8.GetString(plainBytes);
        }
        catch (CryptographicException ex)
        {
            _logger.LogError(ex, "Authentication tag or AAD mismatch decrypting field {FieldId} on entity {EntityId}.", fieldDefinitionId, entityId);
            return "[ENCRYPTED_VALUE_UNREADABLE]";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error decrypting custom field envelope.");
            return "[ENCRYPTED_VALUE_UNREADABLE]";
        }
    }

    public bool CanDecrypt(
        string cipherText,
        Guid tenantId,
        string tenantCode,
        Guid entityId,
        Guid fieldDefinitionId,
        string? customTenantSecret = null)
    {
        if (!IsEncrypted(cipherText)) return true;
        var result = Decrypt(cipherText, tenantId, tenantCode, entityId, fieldDefinitionId, customTenantSecret);
        return result != "[ENCRYPTED_VALUE_UNREADABLE]" && result != "[KEY_DECOMMISSIONED]";
    }

    public int ParsePlatformKeyId(string cipherText)
    {
        if (DetectFormat(cipherText) != EncryptionPayloadFormat.EnvelopeV2Binary) return -1;
        var payload = Convert.FromBase64String(cipherText);
        return TryUnpackV2Envelope(payload, out var kId, out _, out _, out _, out _) ? (int)kId : -1;
    }

    public int ParseTenantKeyVersion(string cipherText)
    {
        if (DetectFormat(cipherText) != EncryptionPayloadFormat.EnvelopeV2Binary) return -1;
        var payload = Convert.FromBase64String(cipherText);
        return TryUnpackV2Envelope(payload, out _, out var tVer, out _, out _, out _) ? (int)tVer : -1;
    }

    private byte[] DeriveFieldKey(int platformKeyId, ushort tenantKeyVersion, string tenantCode, Guid fieldDefinitionId, string? customTenantSecret)
    {
        var rootKey = _keyProvider.GetMasterKey(platformKeyId);
        byte[] tenantSecretBytes;

        if (!string.IsNullOrEmpty(customTenantSecret))
        {
            tenantSecretBytes = Encoding.UTF8.GetBytes(customTenantSecret);
        }
        else
        {
            tenantSecretBytes = HKDF.Expand(HashAlgorithmName.SHA256, rootKey, 32, Encoding.UTF8.GetBytes("SCRIPE:DefaultTenantSecret"));
        }

        var xorKey = XorBytes(rootKey, tenantSecretBytes);
        var salt = Encoding.UTF8.GetBytes(string.IsNullOrWhiteSpace(tenantCode) ? "default" : tenantCode.ToLowerInvariant());
        var prk = HKDF.Extract(HashAlgorithmName.SHA256, xorKey, salt);

        var info = Encoding.UTF8.GetBytes($"SCRIPE:CF:v2:{fieldDefinitionId}:{tenantKeyVersion}");
        return HKDF.Expand(HashAlgorithmName.SHA256, prk, 32, info);
    }

    private string DecryptLegacyV1(string cipherText)
    {
        try
        {
            var base64 = cipherText[LegacyV1Prefix.Length..];
            var payload = Convert.FromBase64String(base64);
            if (payload.Length < NonceSize + TagSize) return cipherText;

            var nonce = new byte[NonceSize];
            var tag = new byte[TagSize];
            var cipherLen = payload.Length - NonceSize - TagSize;
            var cipherBytes = new byte[cipherLen];

            Buffer.BlockCopy(payload, 0, nonce, 0, NonceSize);
            Buffer.BlockCopy(payload, NonceSize, tag, 0, TagSize);
            Buffer.BlockCopy(payload, NonceSize + TagSize, cipherBytes, 0, cipherLen);

            var plainBytes = new byte[cipherLen];
            using (var aesGcm = new AesGcm(_legacyDerivedKey, TagSize))
            {
                aesGcm.Decrypt(nonce, cipherBytes, tag, plainBytes);
            }
            return Encoding.UTF8.GetString(plainBytes);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to decrypt legacy v1 custom field payload.");
            return "[ENCRYPTED_VALUE_UNREADABLE]";
        }
    }

    public string Encrypt(string plainText) => Encrypt(plainText, Guid.Empty, "default", Guid.Empty, Guid.Empty, 1);
    public string Decrypt(string cipherText) => Decrypt(cipherText, Guid.Empty, "default", Guid.Empty, Guid.Empty);
}
