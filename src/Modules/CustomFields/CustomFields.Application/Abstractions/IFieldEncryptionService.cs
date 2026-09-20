namespace CustomFields.Application.Abstractions;

/// <summary>
/// Provides authenticated encryption at rest for sensitive and restricted custom fields (AES-256-GCM).
/// </summary>
public interface IFieldEncryptionService
{
    /// <summary>
    /// Encrypts a plaintext string value using authenticated AES-256-GCM.
    /// If the value is already encrypted, returns it unchanged.
    /// </summary>
    string Encrypt(string plainText);

    /// <summary>
    /// Decrypts a ciphertext string value.
    /// If the value is not encrypted (e.g. legacy stored string), returns it as-is.
    /// </summary>
    string Decrypt(string cipherText);

    /// <summary>
    /// Returns true if the value carries the cryptographic encryption prefix.
    /// </summary>
    bool IsEncrypted(string? value);
}
