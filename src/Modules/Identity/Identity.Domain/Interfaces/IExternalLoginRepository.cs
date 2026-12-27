using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Interface detailing the abstract methods and method signatures for handling external login repository actions.
/// </summary>
public partial interface IExternalLoginRepository : IRepository<ExternalLogin, Guid>
{
    /// <summary>
    /// Find an external login by provider name and provider key.
    /// This is the primary lookup during OIDC/OAuth callback to find the linked User or CustomerAccount.
    /// </summary>
    Task<ExternalLogin?> GetByProviderAsync(
        string providerName,
        string providerKey,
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
    /// Get all external logins for a specific user.
    /// </summary>
    Task<IReadOnlyList<ExternalLogin>> GetByCustomerAccountIdAsync(
        Guid customerAccountId,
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
    /// Find external login for a user by provider name.
    /// Used to check if a user already has a link for a specific provider.
    /// </summary>
    Task<ExternalLogin?> GetByCustomerAccountAndProviderAsync(
        Guid customerAccountId,
        string providerName,
        CancellationToken ct = default
    );

    /// <summary>
    /// Count external logins for a specific user.
    /// Used to prevent unlinking the last identity.
    /// </summary>
    Task<int> CountByUserIdAsync(Guid userId, CancellationToken ct = default);

    /// <summary>
    /// Count external logins for a specific user.
    /// Used to prevent unlinking the last identity.
    /// </summary>
    Task<int> CountByCustomerAccountIdAsync(Guid customerAccountId, CancellationToken ct = default);
}
