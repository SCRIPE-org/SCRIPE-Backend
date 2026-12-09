using Core.Application.Abstractions;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Services;

/// <summary>
/// Authoritative existence and operational-scope checker for the 6 OrganizationCore entity types
/// registered in <see cref="Core.Application.CoreEntityTypeCatalog"/>, enforcing soft-delete
/// filtering, tenant authorization, and operational branch access fail-closed across both
/// cross-module references and <see cref="IEntityReadAuthorizer"/> owned-media checks.
/// </summary>
public sealed partial class OrganizationCoreEntityExistenceChecker(
    ILegalEntityRepository legalEntities,
    IBusinessUnitRepository businessUnits,
    IBranchRepository branches,
    ISiteRepository sites,
    IDepartmentRepository departments,
    ITeamRepository teams,
    ICurrentUser? currentUser = null,
    IOperationalScopeAccessResolver? scopeAccessResolver = null
) : IEntityExistenceChecker
{
    public IReadOnlyList<string> HandledKeys { get; } =
    [
        "organization.legal-entity",
        "organization.business-unit",
        "organization.branch",
        "organization.site",
        "organization.department",
        "organization.team",
    ];

    public async Task<bool> ExistsAsync(
        string entityTypeKey,
        Guid entityId,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        if (
            currentUser is null
            || scopeAccessResolver is null
            || string.IsNullOrWhiteSpace(entityTypeKey)
            || entityId == Guid.Empty
        )
        {
            return false;
        }

        if (
            tenantId is null
            && OrganizationBranchScopeHelper.ResolveEffectiveTenantId(currentUser) is null
            && !OrganizationBranchScopeHelper.IsInteractiveSystemAdmin(currentUser)
        )
        {
            return false;
        }

        var normalizedKey = entityTypeKey.Trim().ToLowerInvariant();
        return normalizedKey switch
        {
            "organization.legal-entity" => await ExistsLegalEntityAsync(entityId, tenantId, ct),
            "organization.business-unit" => await ExistsBusinessUnitAsync(entityId, tenantId, ct),
            "organization.branch" => await ExistsBranchAsync(entityId, tenantId, ct),
            "organization.site" => await ExistsSiteAsync(entityId, tenantId, ct),
            "organization.department" => await ExistsDepartmentAsync(entityId, tenantId, ct),
            "organization.team" => await ExistsTeamAsync(entityId, tenantId, ct),
            _ => false,
        };
    }

    private async Task<bool> ExistsLegalEntityAsync(
        Guid entityId,
        Guid? requestedTenantId,
        CancellationToken ct
    )
    {
        var entity = await legalEntities.GetByIdAsync(entityId, ct);
        return entity is not null
            && !entity.IsDeleted
            && IsTenantAuthorized(entity.TenantId, requestedTenantId);
    }

    private async Task<bool> ExistsBusinessUnitAsync(
        Guid entityId,
        Guid? requestedTenantId,
        CancellationToken ct
    )
    {
        var entity = await businessUnits.GetByIdAsync(entityId, ct);
        return entity is not null
            && !entity.IsDeleted
            && IsTenantAuthorized(entity.TenantId, requestedTenantId);
    }

    private async Task<bool> ExistsBranchAsync(
        Guid entityId,
        Guid? requestedTenantId,
        CancellationToken ct
    )
    {
        var branch = await branches.GetByIdAsync(entityId, ct);
        if (
            branch is null
            || branch.IsDeleted
            || !IsTenantAuthorized(branch.TenantId, requestedTenantId)
        )
        {
            return false;
        }

        return await OrganizationBranchScopeHelper.CanAccessBranchAsync(
            scopeAccessResolver,
            currentUser,
            branch.Id,
            ct,
            branch.TenantId
        );
    }

    private async Task<bool> ExistsSiteAsync(
        Guid entityId,
        Guid? requestedTenantId,
        CancellationToken ct
    )
    {
        var site = await sites.GetByIdAsync(entityId, ct);
        if (site is null || site.IsDeleted || !IsTenantAuthorized(site.TenantId, requestedTenantId))
        {
            return false;
        }

        return await OrganizationBranchScopeHelper.CanAccessBranchAsync(
            scopeAccessResolver,
            currentUser,
            site.BranchId,
            ct,
            site.TenantId
        );
    }

    private async Task<bool> ExistsDepartmentAsync(
        Guid entityId,
        Guid? requestedTenantId,
        CancellationToken ct
    )
    {
        var dept = await departments.GetByIdAsync(entityId, ct);
        if (dept is null || dept.IsDeleted || !IsTenantAuthorized(dept.TenantId, requestedTenantId))
        {
            return false;
        }

        return await OrganizationBranchScopeHelper.CanAccessBranchAsync(
            scopeAccessResolver,
            currentUser,
            dept.BranchId,
            ct,
            dept.TenantId
        );
    }

    private async Task<bool> ExistsTeamAsync(
        Guid entityId,
        Guid? requestedTenantId,
        CancellationToken ct
    )
    {
        var team = await teams.GetByIdAsync(entityId, ct);
        if (team is null || team.IsDeleted || !IsTenantAuthorized(team.TenantId, requestedTenantId))
        {
            return false;
        }

        var dept = team.DepartmentNavigation
            ?? await departments.GetByIdAsync(team.DepartmentId, ct);
        if (dept is null || dept.IsDeleted || !IsTenantAuthorized(dept.TenantId, team.TenantId))
        {
            return false;
        }

        return await OrganizationBranchScopeHelper.CanAccessBranchAsync(
            scopeAccessResolver,
            currentUser,
            dept.BranchId,
            ct,
            team.TenantId
        );
    }

    private bool IsTenantAuthorized(Guid? entityTenantId, Guid? requestedTenantId)
    {
        if (currentUser is null || entityTenantId is null || entityTenantId.Value == Guid.Empty)
        {
            return false;
        }

        if (requestedTenantId is { } explicitTenant)
        {
            return entityTenantId.Value == explicitTenant
                && OrganizationBranchScopeHelper.IsCallerAuthorizedForTenant(
                    currentUser,
                    explicitTenant
                );
        }

        return OrganizationBranchScopeHelper.IsCallerAuthorizedForTenant(
            currentUser,
            entityTenantId.Value
        );
    }
}
