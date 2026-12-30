using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Repository interface for the B2B Enterprise Account Console bounded entities
/// (<see cref="UserSecurityProfile"/>, <see cref="UserPreference"/>, <see cref="UserDelegation"/>,
/// and <see cref="PersonalAccessToken"/>) and related database projections.
/// </summary>
public interface ISovereignAccountRepository
{
    /// <summary>Retrieves or creates the operator's security profile record.</summary>
    Task<UserSecurityProfile> GetOrCreateSecurityProfileAsync(
        Guid userId,
        Guid? tenantId,
        CancellationToken ct = default
    );

    /// <summary>Retrieves the operator's security profile without change tracking.</summary>
    Task<UserSecurityProfile?> GetSecurityProfileReadOnlyAsync(
        Guid userId,
        CancellationToken ct = default
    );

    /// <summary>Retrieves or creates the operator's UI and notification preference record.</summary>
    Task<UserPreference> GetOrCreatePreferenceAsync(
        Guid userId,
        Guid? tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Retrieves an existing tracked preference record or stages a new default record for insertion,
    /// returning whether the record already existed in storage.
    /// </summary>
    Task<(UserPreference Preference, bool AlreadyExisted)> GetOrCreatePreferenceTrackedAsync(
        Guid userId,
        Guid? tenantId,
        CancellationToken ct = default
    );

    /// <summary>Retrieves the operator's preferences without change tracking.</summary>
    Task<UserPreference?> GetPreferenceReadOnlyAsync(Guid userId, CancellationToken ct = default);

    /// <summary>Lists delegations granted by or targeting the operator.</summary>
    Task<IReadOnlyList<UserDelegation>> GetDelegationsAsync(
        Guid userId,
        Guid? tenantId,
        CancellationToken ct = default
    );

    /// <summary>Persists a new delegation record.</summary>
    Task<UserDelegation> AddDelegationAsync(
        UserDelegation delegation,
        CancellationToken ct = default
    );

    /// <summary>Revokes an operator's delegation record if present and authorized.</summary>
    Task<bool> RevokeDelegationAsync(
        Guid userId,
        Guid delegationId,
        CancellationToken ct = default
    );

    /// <summary>Counts the operator's active tenant tokens independently of the recent page.</summary>
    Task<int> CountActivePersonalAccessTokensAsync(
        Guid userId,
        Guid tenantId,
        DateTime nowUtc,
        CancellationToken ct = default
    );

    /// <summary>Lists personal access tokens owned by the operator.</summary>
    Task<IReadOnlyList<PersonalAccessToken>> GetPersonalAccessTokensAsync(
        Guid userId,
        CancellationToken ct = default
    );

    /// <summary>Persists a new personal access token record.</summary>
    Task<PersonalAccessToken> AddPersonalAccessTokenAsync(
        PersonalAccessToken pat,
        CancellationToken ct = default
    );

    /// <summary>Revokes an operator's personal access token if present and owned by the actor.</summary>
    Task<bool> RevokePersonalAccessTokenAsync(
        Guid userId,
        Guid patId,
        CancellationToken ct = default
    );

    /// <summary>Projects the operator's tenant and branch memberships.</summary>
    Task<IReadOnlyList<UserClubMembershipReadModel>> GetClubMembershipsAsync(
        Guid userId,
        CancellationToken ct = default
    );

    /// <summary>Projects role personas available within the specified tenant or platform scope.</summary>
    Task<IReadOnlyList<TenantRolePersonaReadModel>> GetTenantRolePersonasAsync(
        Guid? tenantId,
        CancellationToken ct = default
    );

    /// <summary>Projects enterprise identity providers annotated with the operator's link status.</summary>
    Task<IReadOnlyList<UserIdentityProviderLinkReadModel>> GetIdentityProvidersWithLinksAsync(
        Guid userId,
        Guid? tenantId,
        CancellationToken ct = default
    );

    /// <summary>Computes aggregate active resource usage counts for the current tenant or platform.</summary>
    Task<TenantResourceUsageCounts> GetResourceUsageCountsAsync(
        Guid userId,
        Guid? tenantId,
        CancellationToken ct = default
    );

    /// <summary>Resolves an operator's display name by identifier.</summary>
    Task<string?> ResolveUserDisplayNameAsync(Guid userId, CancellationToken ct = default);

    /// <summary>Retrieves a tracked Personal Access Token by identifier.</summary>
    Task<PersonalAccessToken?> GetPersonalAccessTokenByIdAsync(
        Guid patId,
        CancellationToken ct = default
    );

    /// <summary>Counts active, non-deleted Platform Sovereign super users.</summary>
    Task<int> CountActivePlatformSuperUsersAsync(CancellationToken ct = default);

    /// <summary>Counts active, non-deleted super users belonging to a tenant.</summary>
    Task<int> CountActiveTenantSuperUsersAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>Searches active colleagues strictly scoped to caller's tenancy or platform control plane.</summary>
    Task<IReadOnlyList<global::Identity.Domain.Entities.User>> SearchColleaguesAsync(
        Guid? tenantId,
        bool platformScope,
        Guid excludeUserId,
        string? search,
        int limit,
        CancellationToken ct = default
    );

    /// <summary>Resolves a delegation target colleague inside the caller's authorized boundary.</summary>
    Task<global::Identity.Domain.Entities.User?> ResolveDelegationTargetAsync(
        Guid? tenantId,
        bool platformScope,
        Guid callerUserId,
        Guid? targetUserId,
        string? identifier,
        CancellationToken ct = default
    );
}
