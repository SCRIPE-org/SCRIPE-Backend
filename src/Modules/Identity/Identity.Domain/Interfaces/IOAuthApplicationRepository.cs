using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Interface detailing the abstract methods and method signatures for handling o auth application repository actions.
/// </summary>
public interface IOAuthApplicationRepository : IRepository<OAuthApplication, Guid>
{
    /// <summary>
    /// Get an OAuth application by client ID only when it is platform-wide or belongs
    /// to the supplied authenticated user's tenant. Used by the OIDC authorization flow.
    /// </summary>
    Task<OAuthApplication?> GetByClientIdForAuthorizationAsync(
        string clientId,
        Guid? userTenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get an untracked, non-deleted OAuth application by client ID across all tenants,
    /// bypassing ambient tenant query filters. Used by OIDC token endpoint re-validation
    /// (including <c>client_credentials</c> where there is no end-user principal).
    /// </summary>
    Task<OAuthApplication?> GetByClientIdIgnoreFiltersAsync(
        string clientId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get an OAuth application by its SAML SP Entity ID (Issuer).
    /// Used during SAML IdP flows to identify the calling Service Provider.
    /// </summary>
    Task<OAuthApplication?> GetBySamlSpEntityIdAsync(
        string entityId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get a SAML SP application by Entity ID only when it is platform-wide or belongs
    /// to the supplied authenticated user's tenant. Used by interactive SAML SSO authorization.
    /// </summary>
    Task<OAuthApplication?> GetBySamlSpEntityIdForAuthorizationAsync(
        string entityId,
        Guid? userTenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Check if a SAML SP Entity ID already exists globally across non-deleted applications.
    /// </summary>
    Task<bool> SamlSpEntityIdExistsAsync(
        string entityId,
        Guid? excludeId = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Check if a client_id already exists.
    /// </summary>
    Task<bool> ClientIdExistsAsync(string clientId, CancellationToken ct = default);

    /// <summary>
    /// Get paginated list of OAuth applications for management UI.
    /// </summary>
    Task<(IReadOnlyList<OAuthApplication> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Guid? tenantId = null,
        string? search = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Gets the total number of OAuth applications for a specific tenant.
    /// </summary>
    Task<int> CountByTenantIdAsync(Guid tenantId, CancellationToken ct = default);
}
