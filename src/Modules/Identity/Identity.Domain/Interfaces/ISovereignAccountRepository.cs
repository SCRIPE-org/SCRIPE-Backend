using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Repository interface for the B2B Enterprise Account Console bounded entities
/// (<see cref="AdminSecurityProfile"/>, <see cref="AdminPreference"/>, <see cref="AdminDelegation"/>,
/// and <see cref="PersonalAccessToken"/>) and related database projections.
/// </summary>
public interface ISovereignAccountRepository
{
    /// <summary>Retrieves or creates the administrator's security profile record.</summary>
    Task<UserSecurityProfile> GetOrCreateSecurityProfileAsync(
        Guid adminId,
        Guid? tenantId,
        CancellationToken ct = default
    );

    /// <summary>Retrieves the administrator's security profile without change tracking.</summary>
    Task<UserSecurityProfile?> GetSecurityProfileReadOnlyAsync(
        Guid adminId,
        CancellationToken ct = default
    );

    /// <summary>Retrieves or creates the administrator's UI and notification preference record.</summary>
    Task<UserPreference> GetOrCreatePreferenceAsync(
        Guid adminId,
        Guid? tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Retrieves an existing tracked preference record or stages a new default record for insertion,
    /// returning whether the record already existed in storage.
    /// </summary>
    Task<(UserPreference Preference, bool AlreadyExisted)> GetOrCreatePreferenceTrackedAsync(
        Guid adminId,
        Guid? tenantId,
        CancellationToken ct = default
    );

    /// <summary>Retrieves the administrator's preferences without change tracking.</summary>
    Task<UserPreference?> GetPreferenceReadOnlyAsync(Guid adminId, CancellationToken ct = default);

    /// <summary>Lists delegations granted by or targeting the administrator.</summary>
    Task<IReadOnlyList<UserDelegation>> GetDelegationsAsync(
        Guid adminId,
        Guid? tenantId,
        CancellationToken ct = default
    );

    /// <summary>Persists a new delegation record.</summary>
    Task<UserDelegation> AddDelegationAsync(
        UserDelegation delegation,
        CancellationToken ct = default
    );

    /// <summary>Revokes an administrator's delegation record if present and authorized.</summary>
    Task<bool> RevokeDelegationAsync(
        Guid adminId,
        Guid delegationId,
        CancellationToken ct = default
    );

    /// <summary>Lists personal access tokens owned by the administrator.</summary>
    Task<IReadOnlyList<PersonalAccessToken>> GetPersonalAccessTokensAsync(
        Guid adminId,
        CancellationToken ct = default
    );

    /// <summary>Persists a new personal access token record.</summary>
    Task<PersonalAccessToken> AddPersonalAccessTokenAsync(
        PersonalAccessToken pat,
        CancellationToken ct = default
    );

    /// <summary>Revokes an administrator's personal access token if present and owned by the actor.</summary>
    Task<bool> RevokePersonalAccessTokenAsync(
        Guid adminId,
        Guid patId,
        CancellationToken ct = default
    );

    /// <summary>Projects the administrator's tenant and branch memberships.</summary>
    Task<IReadOnlyList<AdminClubMembershipReadModel>> GetClubMembershipsAsync(
        Guid adminId,
        CancellationToken ct = default
    );

    /// <summary>Projects role personas available within the specified tenant or platform scope.</summary>
    Task<IReadOnlyList<TenantRolePersonaReadModel>> GetTenantRolePersonasAsync(
        Guid? tenantId,
        CancellationToken ct = default
    );

    /// <summary>Projects enterprise identity providers annotated with the administrator's link status.</summary>
    Task<IReadOnlyList<AdminIdentityProviderLinkReadModel>> GetIdentityProvidersWithLinksAsync(
        Guid adminId,
        Guid? tenantId,
        CancellationToken ct = default
    );

    /// <summary>Computes aggregate active resource usage counts for the current tenant or platform.</summary>
    Task<TenantResourceUsageCounts> GetResourceUsageCountsAsync(
        Guid adminId,
        Guid? tenantId,
        CancellationToken ct = default
    );

    /// <summary>Resolves an administrator's display name by identifier.</summary>
    Task<string?> ResolveAdminDisplayNameAsync(Guid adminId, CancellationToken ct = default);

    /// <summary>Retrieves a tracked Personal Access Token by identifier.</summary>
    Task<PersonalAccessToken?> GetPersonalAccessTokenByIdAsync(
        Guid patId,
        CancellationToken ct = default
    );

    /// <summary>Counts active, non-deleted Platform Sovereign super administrators.</summary>
    Task<int> CountActivePlatformSuperAdminsAsync(CancellationToken ct = default);

    /// <summary>Counts active, non-deleted super administrators belonging to a tenant.</summary>
    Task<int> CountActiveTenantSuperAdminsAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>Searches active colleagues strictly scoped to caller's tenancy or platform control plane.</summary>
    Task<IReadOnlyList<global::Identity.Domain.Entities.User>> SearchColleaguesAsync(
        Guid? tenantId,
        bool platformScope,
        Guid excludeAdminId,
        string? search,
        int limit,
        CancellationToken ct = default
    );

    /// <summary>Resolves a delegation target colleague inside the caller's authorized boundary.</summary>
    Task<global::Identity.Domain.Entities.User?> ResolveDelegationTargetAsync(
        Guid? tenantId,
        bool platformScope,
        Guid callerAdminId,
        Guid? targetAdminId,
        string? identifier,
        CancellationToken ct = default
    );
}
