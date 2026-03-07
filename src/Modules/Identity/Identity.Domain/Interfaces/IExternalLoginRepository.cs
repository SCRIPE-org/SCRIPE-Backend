using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Repository interface for ExternalLogin entities.
/// Provides methods for managing external identity links for both Admins and Users.
/// </summary>
public interface IExternalLoginRepository : IRepository<ExternalLogin, Guid>
{
    /// <summary>
    /// Find an external login by provider name and provider key.
    /// This is the primary lookup during OIDC/OAuth callback to find the linked Admin/User.
    /// </summary>
    Task<ExternalLogin?> GetByProviderAsync(
        string providerName,
        string providerKey,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get all external logins for a specific admin.
    /// </summary>
    Task<IReadOnlyList<ExternalLogin>> GetByAdminIdAsync(
        Guid adminId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get all external logins for a specific user.
    /// </summary>
    Task<IReadOnlyList<ExternalLogin>> GetByUserIdAsync(
        Guid userId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Find external login for an admin by provider name.
    /// Used to check if an admin already has a link for a specific provider.
    /// </summary>
    Task<ExternalLogin?> GetByAdminAndProviderAsync(
        Guid adminId,
        string providerName,
        CancellationToken ct = default
    );

    /// <summary>
    /// Find external login for a user by provider name.
    /// Used to check if a user already has a link for a specific provider.
    /// </summary>
    Task<ExternalLogin?> GetByUserAndProviderAsync(
        Guid userId,
        string providerName,
        CancellationToken ct = default
    );

    /// <summary>
    /// Count external logins for a specific admin.
    /// Used to prevent unlinking the last identity.
    /// </summary>
    Task<int> CountByAdminIdAsync(Guid adminId, CancellationToken ct = default);

    /// <summary>
    /// Count external logins for a specific user.
    /// Used to prevent unlinking the last identity.
    /// </summary>
    Task<int> CountByUserIdAsync(Guid userId, CancellationToken ct = default);
}
