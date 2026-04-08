namespace Core.Application.Abstractions;

/// <summary>
/// Dual-mode AES-256 field-level encryption service.
///
/// Two modes:
/// 1. Deterministic (AES-SIV): same input → same ciphertext. Enables exact-match queries.
///    Use for: Email, PhoneNumber (needed for login, OTP verification).
///
/// 2. Random (AES-GCM): same input → different ciphertext each time. Maximum security.
///    Use for: NationalId, BirthDate (never searched).
///
/// Key management: keys stored in configuration, rotated via IKeyRotationService.
/// </summary>
public interface IFieldEncryptionService
{
    /// <summary>
    /// Encrypts a string using deterministic mode (same input → same output).
    /// Suitable for fields that need exact-match searching (WHERE Email = @encrypted).
    /// </summary>
    string EncryptDeterministic(string plainText);

    /// <summary>
    /// Decrypts a deterministically encrypted string.
    /// </summary>
    string DecryptDeterministic(string cipherText);

    /// <summary>
    /// Encrypts a string using random mode (same input → different output each time).
    /// Maximum security — field cannot be searched or compared.
    /// </summary>
    string EncryptRandom(string plainText);

    /// <summary>
    /// Decrypts a randomly encrypted string.
    /// </summary>
    string DecryptRandom(string cipherText);

    /// <summary>
    /// Tries to decrypt (deterministic mode). Returns null on failure.
    /// </summary>
    string? TryDecryptDeterministic(string cipherText);

    /// <summary>
    /// Tries to decrypt (random mode). Returns null on failure.
    /// </summary>
    string? TryDecryptRandom(string cipherText);
}
