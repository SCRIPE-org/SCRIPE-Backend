using Core.Application.Abstractions;

namespace Core.Application.Mapping;

/// <summary>
/// Centralizes encrypted identifier mapping for API DTOs.
/// This keeps raw database <see cref="Guid"/> values out of transit payloads while
/// giving mapping rules a small, auditable API for encryption and safe decryption.
/// </summary>
public sealed class EncryptedIdMapper
{
    private readonly IIdEncryptionService _idEncryption;

    /// <summary>
    /// Creates a new encrypted ID mapper backed by the configured ID encryption service.
    /// </summary>
    /// <param name="idEncryption">The application ID encryption service.</param>
    public EncryptedIdMapper(IIdEncryptionService idEncryption)
    {
        _idEncryption = idEncryption;
    }

    /// <summary>
    /// Encrypts a required entity ID for API responses.
    /// </summary>
    /// <param name="id">The raw entity ID.</param>
    /// <returns>The encrypted ID string safe for API transit.</returns>
    public string Encrypt(Guid id) => _idEncryption.Encrypt(id);

    /// <summary>
    /// Encrypts an optional entity ID for API responses.
    /// </summary>
    /// <param name="id">The raw entity ID, or null.</param>
    /// <returns>The encrypted ID string, or null when <paramref name="id"/> is null.</returns>
    public string? Encrypt(Guid? id) => id.HasValue ? _idEncryption.Encrypt(id.Value) : null;

    /// <summary>
    /// Attempts to decrypt an encrypted ID from an API request.
    /// </summary>
    /// <param name="encryptedId">The encrypted ID string.</param>
    /// <returns>The decrypted <see cref="Guid"/> when valid; otherwise null.</returns>
    public Guid? TryDecrypt(string? encryptedId) =>
        string.IsNullOrWhiteSpace(encryptedId) ? null : _idEncryption.TryDecrypt(encryptedId);
}
