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
        ILogger<FieldEncryptionService> logger
    )
    {
        _keyProvider = keyProvider;
        _logger = logger;

        // Legacy v1 key derivation for backward-compatible decryption of pre-v2 data
        var primaryKey = _keyProvider.GetMasterKey(1);
        _legacyDerivedKey = HKDF.DeriveKey(
            HashAlgorithmName.SHA256,
            primaryKey,
            32,
            info: Encoding.UTF8.GetBytes("SCRIPE:CustomFields:DataAtRest:v1")
        );
    }

    public bool IsEncrypted(string? value) =>
        DetectFormat(value) != EncryptionPayloadFormat.Plaintext;

    public EncryptionPayloadFormat DetectFormat(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return EncryptionPayloadFormat.Plaintext;
        if (value.StartsWith(LegacyV1Prefix, StringComparison.Ordinal))
            return EncryptionPayloadFormat.LegacyV1Text;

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
        string? customTenantSecret = null,
        int? platformKeyId = null
    )
    {
        if (string.IsNullOrEmpty(plainText) || IsEncrypted(plainText))
            return plainText;

        var pKeyId = (uint)(
            platformKeyId.HasValue && platformKeyId.Value > 0
                ? platformKeyId.Value
                : _keyProvider.GetActiveKeyId()
        );
        var tVersion = (ushort)(tenantVersion ?? 1);

        var fieldKey = DeriveFieldKey(
            (int)pKeyId,
            tVersion,
            tenantCode,
            fieldDefinitionId,
            customTenantSecret
        );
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

        var payload = PackV2Envelope(pKeyId, tVersion, nonce, tag, cipherBytes);
        return Convert.ToBase64String(payload);
    }

    public int ParsePlatformKeyId(string cipherText)
    {
        if (DetectFormat(cipherText) != EncryptionPayloadFormat.EnvelopeV2Binary)
            return -1;
        var payload = Convert.FromBase64String(cipherText);
        return TryUnpackV2Envelope(payload, out var kId, out _, out _, out _, out _)
            ? (int)kId
            : -1;
    }

    public int ParseTenantKeyVersion(string cipherText)
    {
        if (DetectFormat(cipherText) != EncryptionPayloadFormat.EnvelopeV2Binary)
            return -1;
        var payload = Convert.FromBase64String(cipherText);
        return TryUnpackV2Envelope(payload, out _, out var tVer, out _, out _, out _)
            ? (int)tVer
            : -1;
    }

    private byte[] DeriveFieldKey(
        int platformKeyId,
        ushort tenantKeyVersion,
        string tenantCode,
        Guid fieldDefinitionId,
        string? customTenantSecret
    )
    {
        var rootKey = _keyProvider.GetMasterKey(platformKeyId);
        byte[] tenantSecretBytes;

        if (!string.IsNullOrEmpty(customTenantSecret))
        {
            tenantSecretBytes = Encoding.UTF8.GetBytes(customTenantSecret);
        }
        else
        {
            tenantSecretBytes = HKDF.Expand(
                HashAlgorithmName.SHA256,
                rootKey,
                32,
                Encoding.UTF8.GetBytes("SCRIPE:DefaultTenantSecret")
            );
        }

        var xorKey = XorBytes(rootKey, tenantSecretBytes);
        var salt = Encoding.UTF8.GetBytes(
            string.IsNullOrWhiteSpace(tenantCode) ? "default" : tenantCode.ToLowerInvariant()
        );
        var prk = HKDF.Extract(HashAlgorithmName.SHA256, xorKey, salt);

        var info = Encoding.UTF8.GetBytes($"SCRIPE:CF:v2:{fieldDefinitionId}:{tenantKeyVersion}");
        return HKDF.Expand(HashAlgorithmName.SHA256, prk, 32, info);
    }

    public string Encrypt(string plainText) =>
        Encrypt(plainText, Guid.Empty, "default", Guid.Empty, Guid.Empty, 1);
}
