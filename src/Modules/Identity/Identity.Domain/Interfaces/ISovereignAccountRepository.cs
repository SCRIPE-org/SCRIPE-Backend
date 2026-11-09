using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Read-only projection of an Administrator's Tenant/Branch membership.
/// </summary>
public sealed record AdminClubMembershipReadModel(
    Guid MembershipId,
    Guid TenantId,
    string TenantName,
    string? TenantSlug,
    string? EditionName,
    string RoleTitle,
    bool IsPrimary,
    DateTime JoinedAtUtc
);

/// <summary>
/// Read-only projection of a role persona available in the current tenant or platform scope.
/// </summary>
public sealed record TenantRolePersonaReadModel(
    Guid RoleId,
    string RoleName,
    string? Description,
    bool IsSystemRole,
    IReadOnlyList<string> PermissionCodes
);

/// <summary>
/// Read-only projection of an enterprise SSO Identity Provider and whether the administrator has linked it.
/// </summary>
public sealed record AdminIdentityProviderLinkReadModel(
    Guid ProviderId,
    string DisplayName,
    string Slug,
    string ProtocolType,
    bool IsLinked,
    string? ExternalSubjectId,
    string? ExternalEmail,
    DateTime? LinkedAtUtc
);

/// <summary>
/// Aggregate resource usage counters for the current tenant/platform.
/// </summary>
public sealed record TenantResourceUsageCounts(
    int ActiveAdminsCount,
    int ActiveRolesCount,
    int ActiveBranchesCount,
    int ActivePasskeysCount
);

/// <summary>
/// Repository interface for the B2B Enterprise Account Console bounded entities
/// (<see cref="AdminSecurityProfile"/>, <see cref="AdminPreference"/>, <see cref="AdminDelegation"/>,
/// and <see cref="PersonalAccessToken"/>) and related database projections.
/// </summary>
public interface ISovereignAccountRepository
{
    // Security Profile
    Task<AdminSecurityProfile> GetOrCreateSecurityProfileAsync(
        Guid adminId,
        Guid? tenantId,
        CancellationToken ct = default
    );
    Task<AdminSecurityProfile?> GetSecurityProfileReadOnlyAsync(
        Guid adminId,
        CancellationToken ct = default
    );

    // Preferences
    Task<AdminPreference> GetOrCreatePreferenceAsync(
        Guid adminId,
        Guid? tenantId,
        CancellationToken ct = default
    );
    Task<AdminPreference?> GetPreferenceReadOnlyAsync(Guid adminId, CancellationToken ct = default);

    // Delegations
    Task<IReadOnlyList<AdminDelegation>> GetDelegationsAsync(
        Guid adminId,
        Guid? tenantId,
        CancellationToken ct = default
    );
    Task<AdminDelegation> AddDelegationAsync(
        AdminDelegation delegation,
        CancellationToken ct = default
    );
    Task<bool> RevokeDelegationAsync(
        Guid adminId,
        Guid delegationId,
        CancellationToken ct = default
    );

    // Personal Access Tokens (PATs)
    Task<IReadOnlyList<PersonalAccessToken>> GetPersonalAccessTokensAsync(
        Guid adminId,
        CancellationToken ct = default
    );
    Task<PersonalAccessToken> AddPersonalAccessTokenAsync(
        PersonalAccessToken pat,
        CancellationToken ct = default
    );
    Task<bool> RevokePersonalAccessTokenAsync(
        Guid adminId,
        Guid patId,
        CancellationToken ct = default
    );

    // Cross-Entity Read Projections
    Task<IReadOnlyList<AdminClubMembershipReadModel>> GetClubMembershipsAsync(
        Guid adminId,
        CancellationToken ct = default
    );
    Task<IReadOnlyList<TenantRolePersonaReadModel>> GetTenantRolePersonasAsync(
        Guid? tenantId,
        CancellationToken ct = default
    );
    Task<IReadOnlyList<AdminIdentityProviderLinkReadModel>> GetIdentityProvidersWithLinksAsync(
        Guid adminId,
        Guid? tenantId,
        CancellationToken ct = default
    );
    Task<TenantResourceUsageCounts> GetResourceUsageCountsAsync(
        Guid adminId,
        Guid? tenantId,
        CancellationToken ct = default
    );
    Task<string?> ResolveAdminDisplayNameAsync(Guid adminId, CancellationToken ct = default);
}
