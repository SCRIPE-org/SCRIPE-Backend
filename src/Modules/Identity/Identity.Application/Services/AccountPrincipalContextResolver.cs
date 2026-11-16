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

    /// <summary>
    /// Initializes a new instance of <see cref="AccountPrincipalContextResolver"/>.
    /// </summary>
    public AccountPrincipalContextResolver(
        ISovereignAccountRepository sovereignRepo,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser
    )
    {
        _sovereignRepo = sovereignRepo;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
    }

    /// <inheritdoc />
    public async Task<AccountPrincipalContextDto> ResolveAsync(
        Admin admin,
        CancellationToken ct = default
    )
    {
        var isPlatformAdmin = !admin.TenantId.HasValue || admin.TenantId.Value == Guid.Empty;
        var principalKind = isPlatformAdmin ? "PlatformAdmin" : "TenantUser";

        var hasPlatformSuperRole =
            isPlatformAdmin
            && admin.AdminRoles.Any(ar =>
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

        var memberships = await _sovereignRepo.GetClubMembershipsAsync(admin.Id, ct);

        Guid? activeTenantGuid = isPlatformAdmin ? null : admin.TenantId;
        var activeMembership = activeTenantGuid.HasValue
            ? memberships.FirstOrDefault(m => m.TenantId == activeTenantGuid.Value)
                ?? memberships.FirstOrDefault(m => m.IsPrimary)
            : null;

        var activeTenantName = isPlatformAdmin
            ? null
            : (!string.IsNullOrWhiteSpace(admin.Tenant?.Name)
                ? admin.Tenant.Name
                : activeMembership?.TenantName ?? admin.ClubAffiliation);

        var activeBranchName = isPlatformAdmin
            ? null
            : (!string.IsNullOrWhiteSpace(admin.ActiveBranchName)
                ? admin.ActiveBranchName
                : null);

        var availableBranches = isPlatformAdmin
            ? Array.Empty<AccountBranchOptionDto>()
            : memberships
                .DistinctBy(m => m.TenantId)
                .Select(m => new AccountBranchOptionDto(
                    BranchId: _idEncryption.Encrypt(m.TenantId),
                    BranchName: m.TenantName,
                    IsCurrent: activeTenantGuid.HasValue && m.TenantId == activeTenantGuid.Value
                ))
                .ToArray();

        var isSolePrimaryOwner = false;
        if (hasStandingRootAuthority)
        {
            isSolePrimaryOwner =
                await _sovereignRepo.CountActivePlatformSuperAdminsAsync(ct) <= 1;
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
            : (!string.IsNullOrWhiteSpace(activeTenantName)
                ? activeTenantName
                : "Tenant Workspace");

        return new AccountPrincipalContextDto(
            PrincipalKind: principalKind,
            IsSuperAdmin: isSuperAdmin,
            ControlPlaneLabel: controlPlaneLabel,
            ActiveTenantId: activeTenantGuid.HasValue
                ? _idEncryption.Encrypt(activeTenantGuid.Value)
                : null,
            ActiveTenantName: activeTenantName,
            ActiveBranchId: null,
            ActiveBranchName: activeBranchName,
            IsSolePrimaryOwner: isSolePrimaryOwner,
            HasStandingRootAuthority: hasStandingRootAuthority,
            AvailableBranches: availableBranches
        );
    }
}
