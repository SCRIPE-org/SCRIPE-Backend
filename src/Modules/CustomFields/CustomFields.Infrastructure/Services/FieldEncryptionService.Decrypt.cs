using System.Security.Cryptography;
using System.Text;
using CustomFields.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace CustomFields.Infrastructure.Services;

/// <summary>
/// Represents the FieldEncryptionService type.
/// </summary>
public sealed partial class FieldEncryptionService
{
    public string Decrypt(
        string cipherText,
        Guid tenantId,
        string tenantCode,
        Guid entityId,
        Guid fieldDefinitionId,
        string? customTenantSecret = null
    )
    {
        var format = DetectFormat(cipherText);
        if (format == EncryptionPayloadFormat.Plaintext)
            return cipherText;
        if (format == EncryptionPayloadFormat.LegacyV1Text)
            return DecryptLegacyV1(cipherText);

        byte[] payload;
        try
        {
            payload = Convert.FromBase64String(cipherText);
        }
        catch
        {
            return "[ENCRYPTED_VALUE_UNREADABLE]";
        }

        if (
            !TryUnpackV2Envelope(
                payload,
                out var platformKeyId,
                out var tenantVer,
                out var nonce,
                out var tag,
                out var cipherBytes
            )
        )
        {
            _logger.LogWarning("Malformed v2 envelope payload for entity {EntityId}.", entityId);
            return cipherText;
        }

        var minVer = _keyProvider.GetMinDecryptionVersion();
        if (platformKeyId < minVer)
        {
            _logger.LogError(
                "Platform key ID {KeyId} is below minimum allowed version {MinVer}. Key is decommissioned.",
                platformKeyId,
                minVer
            );
            return "[KEY_DECOMMISSIONED]";
        }

        var fieldKey = DeriveFieldKey(
            (int)platformKeyId,
            tenantVer,
            tenantCode,
            fieldDefinitionId,
            customTenantSecret
        );
        var aad = BuildAad(tenantId, entityId, fieldDefinitionId);

        try
        {
            var plainBytes = new byte[cipherBytes.Length];
            using (var aesGcm = new AesGcm(fieldKey, TagSize))
            {
                aesGcm.Decrypt(nonce, cipherBytes, tag, plainBytes, aad);
            }

            return Encoding.UTF8.GetString(plainBytes);
        }
        catch (CryptographicException ex)
        {
            if (
                tenantId != Guid.Empty
                || !string.Equals(tenantCode, "default", StringComparison.OrdinalIgnoreCase)
                || entityId != Guid.Empty
                || fieldDefinitionId != Guid.Empty
                || customTenantSecret != null
            )
            {
                try
                {
                    var fallbackKey = DeriveFieldKey(
                        (int)platformKeyId,
                        tenantVer,
                        "default",
                        Guid.Empty,
                        null
                    );
                    var fallbackAad = BuildAad(Guid.Empty, Guid.Empty, Guid.Empty);
                    var fallbackPlainBytes = new byte[cipherBytes.Length];
                    using (var fallbackGcm = new AesGcm(fallbackKey, TagSize))
                    {
                        fallbackGcm.Decrypt(
                            nonce,
                            cipherBytes,
                            tag,
                            fallbackPlainBytes,
                            fallbackAad
                        );
                    }

                    _logger.LogWarning(
                        "Fallback decryption succeeded using default envelope context for field {FieldId} on entity {EntityId}.",
                        fieldDefinitionId,
                        entityId
                    );
                    return Encoding.UTF8.GetString(fallbackPlainBytes);
                }
                catch
                {
                    // Fallback attempt failed; fall through to standard error log
                }
            }

            _logger.LogError(
                ex,
                "Authentication tag or AAD mismatch decrypting field {FieldId} on entity {EntityId}.",
                fieldDefinitionId,
                entityId
            );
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
        string? customTenantSecret = null
    )
    {
        if (!IsEncrypted(cipherText))
            return true;
        var result = Decrypt(
            cipherText,
            tenantId,
            tenantCode,
            entityId,
            fieldDefinitionId,
            customTenantSecret
        );
        return result != "[ENCRYPTED_VALUE_UNREADABLE]" && result != "[KEY_DECOMMISSIONED]";
    }

    private string DecryptLegacyV1(string cipherText)
    {
        try
        {
            var base64 = cipherText[LegacyV1Prefix.Length..];
            var payload = Convert.FromBase64String(base64);
            if (payload.Length < NonceSize + TagSize)
                return cipherText;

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

    public string Decrypt(string cipherText) =>
        Decrypt(cipherText, Guid.Empty, "default", Guid.Empty, Guid.Empty);
}
