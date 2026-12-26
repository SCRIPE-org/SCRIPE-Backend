using Core.Application.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Account;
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
        global::Identity.Domain.Entities.User admin,
        CancellationToken ct = default
    ) => ResolveAsync(admin, prefetchedMemberships: null, ct);

    /// <inheritdoc />
    public async Task<AccountPrincipalContextDto> ResolveAsync(
        global::Identity.Domain.Entities.User admin,
        IReadOnlyList<UserClubMembershipReadModel>? prefetchedMemberships,
        CancellationToken ct = default
    )
    {
        var isPlatformAdmin = !admin.TenantId.HasValue || admin.TenantId.Value == Guid.Empty;
        var principalKind = isPlatformAdmin ? "PlatformAdmin" : "TenantUser";

        var hasPlatformSuperRole =
            isPlatformAdmin
            && admin.UserRoles.Any(ar =>
                ar.Role is { IsSystem: true }
                && !ar.Role.TenantId.HasValue
                && ar.Role.Code.Contains("SUPER_ADMIN", StringComparison.OrdinalIgnoreCase)
            );

        var isSuperAdmin =
            admin.IsSuperAdmin
            || admin.IsProtected
            || hasPlatformSuperRole
            || (isPlatformAdmin && _currentUser.IsSuperAdmin);

        var hasStandingRootAuthority =
            isPlatformAdmin && (admin.IsSuperAdmin || admin.IsProtected || hasPlatformSuperRole);

        var memberships =
            prefetchedMemberships
            ?? await _sovereignRepo.GetClubMembershipsAsync(admin.Id, ct)
            ?? [];

        Guid? activeTenantGuid = isPlatformAdmin
            ? null
            : (
                _currentUser.IsMembershipContext
                && _currentUser.EffectiveTenantId is { } effTenantId
                && effTenantId != Guid.Empty
                    ? effTenantId
                    : admin.TenantId
            );
        var activeMembership = activeTenantGuid.HasValue
            ? memberships.FirstOrDefault(m => m.TenantId == activeTenantGuid.Value)
                ?? memberships.FirstOrDefault(m => m.IsPrimary)
            : null;

        var activeTenantName = isPlatformAdmin
            ? null
            : (
                admin.Tenant is not null
                && activeTenantGuid.HasValue
                && admin.Tenant.Id == activeTenantGuid.Value
                && !string.IsNullOrWhiteSpace(admin.Tenant.Name)
                    ? admin.Tenant.Name
                    : activeMembership?.TenantName
                        ?? (
                            !string.IsNullOrWhiteSpace(admin.Tenant?.Name)
                                ? admin.Tenant.Name
                                : admin.ClubAffiliation
                        )
            );

        var branchResolution = await ResolveAccessibleBranchesAsync(
            activeTenantGuid,
            admin.ActiveBranchName,
            _branchReader,
            _scopeAccessResolver,
            _idEncryption,
            ct
        );

        var isSolePrimaryOwner = false;
        if (hasStandingRootAuthority)
        {
            isSolePrimaryOwner = await _sovereignRepo.CountActivePlatformSuperAdminsAsync(ct) <= 1;
        }
        else if (!isPlatformAdmin && activeTenantGuid.HasValue)
        {
            var isTenantPrimaryOrSuper =
                admin.IsSuperAdmin || admin.IsProtected || memberships.Any(m => m.IsPrimary);
            if (isTenantPrimaryOrSuper)
            {
                isSolePrimaryOwner =
                    await _sovereignRepo.CountActiveTenantSuperAdminsAsync(
                        activeTenantGuid.Value,
                        ct
                    ) <= 1;
            }
        }

        var controlPlaneLabel = isPlatformAdmin
            ? "Platform Sovereign"
            : (
                !string.IsNullOrWhiteSpace(activeTenantName) ? activeTenantName : "Tenant Workspace"
            );

        return new AccountPrincipalContextDto(
            PrincipalKind: principalKind,
            IsSuperAdmin: isSuperAdmin,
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
