using Core.Application.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Account;
using Identity.Application.DTOs.User;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Services;

/// <summary>
/// Resolves canonical <see cref="AccountPrincipalContextDto"/> separation metadata across
/// Account Context, Dossier, Plan, and Governance surfaces.
/// </summary>
public sealed class AccountPrincipalContextResolver : IAccountPrincipalContextResolver
{
    private readonly ISovereignAccountRepository _sovereignRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly IBranchOperationsReader? _branchReader;
    private readonly IOperationalScopeAccessResolver? _scopeAccessResolver;

    /// <summary>
    /// Initializes a new instance of <see cref="AccountPrincipalContextResolver"/>.
    /// </summary>
    public AccountPrincipalContextResolver(
        ISovereignAccountRepository sovereignRepo,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        IBranchOperationsReader? branchReader = null,
        IOperationalScopeAccessResolver? scopeAccessResolver = null
    )
    {
        _sovereignRepo = sovereignRepo;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _branchReader = branchReader;
        _scopeAccessResolver = scopeAccessResolver;
    }

    /// <inheritdoc />
    public Task<AccountPrincipalContextDto> ResolveAsync(
        global::Identity.Domain.Entities.User user,
        CancellationToken ct = default
    ) => ResolveAsync(user, prefetchedMemberships: null, ct);

    /// <inheritdoc />
    public async Task<AccountPrincipalContextDto> ResolveAsync(
        global::Identity.Domain.Entities.User user,
        IReadOnlyList<UserClubMembershipReadModel>? prefetchedMemberships,
        CancellationToken ct = default
    )
    {
        var isPlatformUser = !user.TenantId.HasValue || user.TenantId.Value == Guid.Empty;
        var principalKind = isPlatformUser ? "PlatformUser" : "TenantUser";

        // Account protection and standing ownership restrict destructive actions.
        // Neither is a grant of privilege to the active session.
        var isSuperUser = user.IsSuperUser && !IsScopedSession(_currentUser);
        var hasStandingRootAuthority = isPlatformUser && isSuperUser;

        var memberships =
            prefetchedMemberships
            ?? await _sovereignRepo.GetClubMembershipsAsync(user.Id, ct)
            ?? [];

        Guid? activeTenantGuid = isPlatformUser
            ? null
            : (
                _currentUser.IsMembershipContext
                && _currentUser.EffectiveTenantId is { } effTenantId
                && effTenantId != Guid.Empty
                    ? effTenantId
                    : user.TenantId
            );
        var activeMembership = activeTenantGuid.HasValue
            ? memberships.FirstOrDefault(m => m.TenantId == activeTenantGuid.Value)
                ?? memberships.FirstOrDefault(m => m.IsPrimary)
            : null;

        var activeTenantName = isPlatformUser
            ? null
            : (
                user.Tenant is not null
                && activeTenantGuid.HasValue
                && user.Tenant.Id == activeTenantGuid.Value
                && !string.IsNullOrWhiteSpace(user.Tenant.Name)
                    ? user.Tenant.Name
                    : activeMembership?.TenantName
                        ?? (
                            !string.IsNullOrWhiteSpace(user.Tenant?.Name)
                                ? user.Tenant.Name
                                : user.ClubAffiliation
                        )
            );

        var branchResolution = await ResolveAccessibleBranchesAsync(
            activeTenantGuid,
            user.ActiveBranchName,
            _branchReader,
            _scopeAccessResolver,
            _idEncryption,
            ct
        );

        var isSolePrimaryOwner = false;
        if (RequiresPlatformOwnerProtection(user))
        {
            isSolePrimaryOwner = await _sovereignRepo.CountActivePlatformSuperUsersAsync(ct) <= 1;
        }
        else if (!isPlatformUser && activeTenantGuid.HasValue)
        {
            var isTenantPrimaryOrSuper =
                user.IsSuperUser || user.IsProtected || memberships.Any(m => m.IsPrimary);
            if (isTenantPrimaryOrSuper)
            {
                isSolePrimaryOwner =
                    await _sovereignRepo.CountActiveTenantSuperUsersAsync(
                        activeTenantGuid.Value,
                        ct
                    ) <= 1;
            }
        }

        var controlPlaneLabel = isPlatformUser
            ? "Platform Sovereign"
            : (
                !string.IsNullOrWhiteSpace(activeTenantName) ? activeTenantName : "Tenant Workspace"
            );

        return new AccountPrincipalContextDto(
            PrincipalKind: principalKind,
            IsSuperUser: isSuperUser,
            ControlPlaneLabel: controlPlaneLabel,
            ActiveTenantId: activeTenantGuid.HasValue
                ? _idEncryption.Encrypt(activeTenantGuid.Value)
                : null,
            ActiveTenantName: activeTenantName,
            ActiveBranchId: branchResolution.ActiveBranchId,
            ActiveBranchName: branchResolution.ActiveBranchName,
            IsSolePrimaryOwner: isSolePrimaryOwner,
            HasStandingRootAuthority: hasStandingRootAuthority,
            AvailableBranches: branchResolution.AvailableBranches
        );
    }

    // Structural ownership protects the account even when the caller's current
    // session cannot exercise privileged actions.
    internal static bool RequiresPlatformOwnerProtection(global::Identity.Domain.Entities.User user) =>
        (!user.TenantId.HasValue || user.TenantId == Guid.Empty)
        && (
            user.IsSuperUser
            || user.IsProtected
            || user.UserRoles.Any(ar =>
                ar.Role is { IsSystem: true }
                && !ar.Role.TenantId.HasValue
                && ar.Role.Code.Contains("SUPER_USER", StringComparison.OrdinalIgnoreCase)
            )
        );

    internal static bool IsScopedSession(ICurrentUser currentUser) =>
        currentUser.IsPersonalAccessToken || currentUser.IsMembershipContext;

    internal static UserResponse ApplySessionScope(UserResponse home, ICurrentUser currentUser)
    {
        if (!IsScopedSession(currentUser))
            return home;

        // A token has scopes, not an unrestricted role. Membership role codes belong
        // to the effective tenant and must never inherit the home role's metadata.
        IReadOnlyList<UserRoleResponse> roles = currentUser.IsPersonalAccessToken
            ? []
            : currentUser.Roles
                .Where(code => !string.IsNullOrWhiteSpace(code))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Select(code => new UserRoleResponse(
                    RoleId: string.Empty,
                    RoleNameEn: code,
                    RoleNameAr: code,
                    RoleCode: code,
                    TenantId: null,
                    TenantName: null,
                    InheritToChildren: false,
                    ExpiresAt: null,
                    Priority: 999
                ))
                .ToList();
        return home with
        {
            IsSuperUser = false,
            Roles = roles,
            Permissions = currentUser.Permissions.Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            RestrictedFields = currentUser.IsMembershipContext
                ? currentUser.RestrictedFields
                : home.RestrictedFields,
        };
    }

    internal static async Task<(
        string? ActiveBranchId,
        string? ActiveBranchName,
        IReadOnlyList<AccountBranchOptionDto> AvailableBranches
    )> ResolveAccessibleBranchesAsync(
        Guid? tenantId,
        string? persistedBranchName,
        IBranchOperationsReader? branchReader,
        IOperationalScopeAccessResolver? scopeAccessResolver,
        IIdEncryptionService? idEncryption,
        CancellationToken ct = default
    )
    {
        if (
            !tenantId.HasValue
            || tenantId.Value == Guid.Empty
            || branchReader is null
            || scopeAccessResolver is null
            || idEncryption is null
        )
        {
            return (null, null, Array.Empty<AccountBranchOptionDto>());
        }

        var activeBranches = await branchReader.GetActiveByTenantAsync(tenantId.Value, ct);
        if (activeBranches.Count == 0)
        {
            return (null, null, Array.Empty<AccountBranchOptionDto>());
        }

        var candidateIds = activeBranches
            .Where(static b => b.BranchId != Guid.Empty)
            .Select(static b => b.BranchId)
            .Distinct()
            .ToArray();
        if (candidateIds.Length == 0)
        {
            return (null, null, Array.Empty<AccountBranchOptionDto>());
        }

        var accessibleIds = await scopeAccessResolver.GetAccessibleBranchIdsAsync(
            tenantId.Value,
            candidateIds,
            ct: ct
        );
        var accessibleSet = accessibleIds.ToHashSet();
        var authorizedBranches = activeBranches
            .Where(b => accessibleSet.Contains(b.BranchId))
            .DistinctBy(static b => b.BranchId)
            .OrderBy(static b => b.BranchName, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (authorizedBranches.Length == 0)
        {
            return (null, null, Array.Empty<AccountBranchOptionDto>());
        }

        var trimmedPersistedName = string.IsNullOrWhiteSpace(persistedBranchName)
            ? null
            : persistedBranchName.Trim();
        var matchedBranch = trimmedPersistedName is null
            ? null
            : authorizedBranches.FirstOrDefault(b =>
                string.Equals(
                    b.BranchName,
                    trimmedPersistedName,
                    StringComparison.OrdinalIgnoreCase
                )
            );

        var activeBranchId = matchedBranch is not null
            ? idEncryption.Encrypt(matchedBranch.BranchId)
            : null;
        var activeBranchName = matchedBranch?.BranchName;
        var availableBranches = authorizedBranches
            .Select(b => new AccountBranchOptionDto(
                BranchId: idEncryption.Encrypt(b.BranchId),
                BranchName: b.BranchName,
                IsCurrent: matchedBranch is not null && b.BranchId == matchedBranch.BranchId
            ))
            .ToArray();

        return (activeBranchId, activeBranchName, availableBranches);
    }
}
