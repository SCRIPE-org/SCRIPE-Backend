using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Interface detailing the abstract methods and method signatures for handling user passkey repository actions.
/// </summary>
public interface IUserPasskeyRepository : IRepository<UserPasskey, Guid>
{
    /// <summary>
    /// Get a passkey by its credential ID (base64url encoded).
    /// Used during authentication to look up the matching credential.
    /// </summary>
    Task<UserPasskey?> GetByCredentialIdAsync(string credentialId, CancellationToken ct = default);

    /// <summary>
    /// Get all passkeys for a user (for management UI and excludeCredentials during registration).
    /// </summary>
    Task<List<UserPasskey>> GetByUserIdAsync(Guid userId, CancellationToken ct = default);

    /// <summary>
    /// Check if a credential ID already exists (prevent duplicate registration).
    /// </summary>
    Task<bool> CredentialExistsAsync(string credentialId, CancellationToken ct = default);

    /// <summary>
    /// Get passkeys by operational user handle (base64url of user ID).
    /// Used during discoverable credential authentication.
    /// </summary>
    Task<List<UserPasskey>> GetByOperationalUserHandleAsync(Guid userId, CancellationToken ct = default);

    /// <summary>Counts registered passkeys for an operator.</summary>
    Task<int> CountByUserIdAsync(Guid userId, CancellationToken ct = default);
}
