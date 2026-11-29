using CustomFields.Domain.Enums;

namespace CustomFields.Application.Abstractions;

/// <summary>
/// Provides enterprise authenticated envelope encryption at rest for sensitive custom fields (AES-256-GCM + HKDF).
/// Enforces self-describing binary magic frames, multi-tenant BYOK derivation, and AAD context binding.
/// </summary>
public interface IFieldEncryptionService
{
    /// <summary>
    /// Returns true if the value carries any recognized cryptographic envelope framing (v2 binary or v1 text).
    /// </summary>
    bool IsEncrypted(string? value);

    /// <summary>
    /// Detects the wire format of a stored custom field value.
    /// </summary>
    EncryptionPayloadFormat DetectFormat(string? value);

    /// <summary>
    /// Encrypts plaintext using binary envelope framing (v2), HKDF key derivation, and AAD context binding.
    /// </summary>
    string Encrypt(
        string plainText,
        Guid tenantId,
        string tenantCode,
        Guid entityId,
        Guid fieldDefinitionId,
        int? tenantVersion = null,
        string? customTenantSecret = null,
        int? platformKeyId = null
    );

    /// <summary>
    /// Decrypts a ciphertext value using binary envelope framing (v2) and validates AAD context binding.
    /// Falls back gracefully to legacy v1 or unencrypted plaintext.
    /// </summary>
    string Decrypt(
        string cipherText,
        Guid tenantId,
        string tenantCode,
        Guid entityId,
        Guid fieldDefinitionId,
        string? customTenantSecret = null
    );

    /// <summary>
    /// Checks if a ciphertext payload is valid and decryptable without raising exceptions.
    /// </summary>
    bool CanDecrypt(
        string cipherText,
        Guid tenantId,
        string tenantCode,
        Guid entityId,
        Guid fieldDefinitionId,
        string? customTenantSecret = null
    );

    /// <summary>
    /// Extracts the platform key ID from the ciphertext envelope header. Returns -1 if not binary v2.
    /// </summary>
    int ParsePlatformKeyId(string cipherText);

    /// <summary>
    /// Extracts the tenant key version from the ciphertext envelope header. Returns -1 if not binary v2.
    /// </summary>
    int ParseTenantKeyVersion(string cipherText);

    /// <summary>
    /// Encrypts raw tenant secret using platform root key for storage.
    /// </summary>
    string EncryptTenantSecret(string rawSecret, int platformKeyId = 0);

    /// <summary>
    /// Decrypts stored tenant secret using platform root key.
    /// </summary>
    string DecryptTenantSecret(string encryptedSecret, int platformKeyId = 0);

    /// <summary>Legacy single-argument encrypt overload for backward compatibility.</summary>
    string Encrypt(string plainText);

    /// <summary>Legacy single-argument decrypt overload for backward compatibility.</summary>
    string Decrypt(string cipherText);
}
