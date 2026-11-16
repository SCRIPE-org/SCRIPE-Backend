using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Interface detailing the abstract methods and method signatures for handling admin passkey repository actions.
/// </summary>
public interface IAdminPasskeyRepository : IRepository<AdminPasskey, Guid>
{
    /// <summary>
    /// Get a passkey by its credential ID (base64url encoded).
    /// Used during authentication to look up the matching credential.
    /// </summary>
    Task<AdminPasskey?> GetByCredentialIdAsync(string credentialId, CancellationToken ct = default);

    /// <summary>
    /// Get all passkeys for an admin (for management UI and excludeCredentials during registration).
    /// </summary>
    Task<List<AdminPasskey>> GetByAdminIdAsync(Guid adminId, CancellationToken ct = default);

    /// <summary>
    /// Check if a credential ID already exists (prevent duplicate registration).
    /// </summary>
    Task<bool> CredentialExistsAsync(string credentialId, CancellationToken ct = default);

    /// <summary>
    /// Get passkeys by admin user handle (base64url of admin ID).
    /// Used during discoverable credential authentication.
    /// </summary>
    Task<List<AdminPasskey>> GetByAdminUserHandleAsync(
        Guid adminId,
        CancellationToken ct = default
    );

    /// <summary>Counts registered passkeys for an administrator.</summary>
    Task<int> CountByAdminIdAsync(Guid adminId, CancellationToken ct = default);
}
