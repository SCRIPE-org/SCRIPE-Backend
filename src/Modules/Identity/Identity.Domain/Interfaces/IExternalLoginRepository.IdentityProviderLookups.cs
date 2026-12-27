using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Identity-provider-scoped lookups used by federated sign-in and linking.
/// An external identity is uniquely <c>(IdentityProviderId, ProviderKey)</c>; rows created before
/// <c>IdentityProviderId</c> was recorded are matched by <c>(ProviderName == provider slug)</c> as a legacy fallback.
/// </summary>
public partial interface IExternalLoginRepository
{
    /// <summary>
    /// Lists the external logins (one per linked user workspace/user) whose provider is exactly <paramref name="identityProviderId"/> and whose
    /// <c>ProviderKey</c> (the IdP's stable subject) equals <paramref name="providerKey"/>. Untracked.
    /// </summary>
    Task<IReadOnlyList<ExternalLogin>> ListByIdentityProviderAndKeyAsync(
        Guid identityProviderId,
        string providerKey,
        CancellationToken ct = default
    );

    /// <summary>
    /// Legacy fallback: lists logins created before <c>IdentityProviderId</c> was stored
    /// (<c>IdentityProviderId IS NULL</c>) by provider slug and subject. Untracked.
    /// </summary>
    Task<IReadOnlyList<ExternalLogin>> ListLegacyBySlugAndKeyAsync(
        string providerName,
        string providerKey,
        CancellationToken ct = default
    );

    /// <summary>
    /// Finds the user's login for this provider (by <paramref name="identityProviderId"/>, or legacy slug match).
    /// Used to detect an already-linked, possibly different, external subject (subject-swap guard). Untracked.
    /// </summary>
    Task<ExternalLogin?> GetByUserAndIdentityProviderAsync(
        Guid userId,
        Guid identityProviderId,
        string providerName,
        CancellationToken ct = default
    );

    /// <summary>
    /// Finds the user's login for this provider (by <paramref name="identityProviderId"/>, or legacy slug match). Untracked.
    /// </summary>
    Task<ExternalLogin?> GetByCustomerAccountAndIdentityProviderAsync(
        Guid customerAccountId,
        Guid identityProviderId,
        string providerName,
        CancellationToken ct = default
    );

    /// <summary>
    /// Stamps <c>LastUsedAt</c> and back-fills <c>IdentityProviderId</c> on a legacy row, via one set-based UPDATE.
    /// </summary>
    Task MarkUsedAsync(
        Guid externalLoginId,
        Guid identityProviderId,
        DateTime utcNow,
        CancellationToken ct = default
    );
}
