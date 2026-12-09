using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.Extensions.DependencyInjection;

namespace CatalogPricing.Application.Authorization;

/// <summary>
/// Resolves resolved operational scope permissions for CatalogPricing list/filter queries.
/// </summary>
public sealed record CatalogPricingAccessibleScopeFilter(
    bool IsTenantWide,
    IReadOnlySet<Guid> AllowedBranchIds,
    IReadOnlySet<Guid> AllowedDepartmentIds,
    IReadOnlySet<Guid> AllowedSiteIds,
    IReadOnlySet<Guid> AllowedProfileIds,
    IReadOnlySet<Guid> AllowedResourceIds
);

/// <summary>
/// Enforces Identity's operational-data-scope decisions primarily against OrganizationCore
/// coordinates (<c>BranchId</c>/<c>SiteId</c>/<c>DepartmentId</c>) and explicit tenant-wide scope,
/// using optional Venue <see cref="IFacilityResourceProfileReader"/> only as a fallback when a
/// Venue resource profile is involved. Unscoped records fail closed unless tenant-wide scope holds.
/// </summary>
public sealed partial class CatalogPricingOperationalScopeGuard
{
    private readonly ICurrentUser _currentUser;
    private readonly IFacilityResourceProfileReader? _profiles;
    private readonly IOperationalScopeAccessResolver _scope;
    private readonly IDepartmentReader? _departments;

    [ActivatorUtilitiesConstructor]
    public CatalogPricingOperationalScopeGuard(
        ICurrentUser currentUser,
        IOperationalScopeAccessResolver scope,
        IFacilityResourceProfileReader? profiles = null,
        IDepartmentReader? departments = null
    )
    {
        ArgumentNullException.ThrowIfNull(currentUser);
        ArgumentNullException.ThrowIfNull(scope);

        _currentUser = currentUser;
        _scope = scope;
        _profiles = profiles;
        _departments = departments;
    }

    /// <summary>Compatibility overload preserving positional test construction.</summary>
    public CatalogPricingOperationalScopeGuard(
        ICurrentUser currentUser,
        IFacilityResourceProfileReader? profiles,
        IOperationalScopeAccessResolver scope
    )
        : this(currentUser, scope, profiles, null) { }

    public Task<bool> HasTenantWideScopeAsync(Guid tenantId, CancellationToken ct = default) =>
        !IsTenantContextValid(tenantId)
            ? Task.FromResult(false)
            : _scope.HasTenantWideScopeAsync(tenantId, ct: ct);

    public Task<Result> EnsureCanAccessAsync(
        Guid tenantId,
        Guid facilityResourceProfileId,
        CancellationToken ct = default
    ) =>
        EnsureCanAccessScopeAsync(
            tenantId,
            branchId: null,
            siteId: null,
            departmentId: null,
            facilityResourceProfileId: facilityResourceProfileId,
            schedulableResourceId: null,
            ct: ct
        );

    public Task<Result> EnsureCanAccessAsync(
        Guid tenantId,
        Guid? facilityResourceProfileId,
        Guid? schedulableResourceId,
        CancellationToken ct = default
    ) =>
        EnsureCanAccessScopeAsync(
            tenantId,
            branchId: null,
            siteId: null,
            departmentId: null,
            facilityResourceProfileId: facilityResourceProfileId,
            schedulableResourceId: schedulableResourceId,
            ct: ct
        );

    public async Task<Result> EnsureCanAccessScopeAsync(
        Guid tenantId,
        Guid? branchId,
        Guid? siteId,
        Guid? departmentId,
        Guid? facilityResourceProfileId = null,
        Guid? schedulableResourceId = null,
        CancellationToken ct = default
    )
    {
        if (!IsTenantContextValid(tenantId))
            return NotFound();

        var hasAnyScope = false;

        if (departmentId is { } dId && dId != Guid.Empty)
        {
            hasAnyScope = true;
            if (_departments is null)
                return NotFound();

            var department = await _departments.GetByIdAsync(tenantId, dId, ct);
            if (!department.IsSuccess || department.Value.BranchId == Guid.Empty)
                return NotFound();

            if (
                branchId is { } expectedBranch
                && expectedBranch != Guid.Empty
                && department.Value.BranchId != expectedBranch
            )
                return NotFound();

            if (!await _scope.CanAccessBranchAsync(tenantId, department.Value.BranchId, ct: ct))
                return NotFound();
        }

        if (branchId is { } bId && bId != Guid.Empty)
        {
            hasAnyScope = true;
            if (!await _scope.CanAccessBranchAsync(tenantId, bId, ct: ct))
                return NotFound();
        }

        if (facilityResourceProfileId is { } profileId && profileId != Guid.Empty)
        {
            hasAnyScope = true;
            var profileAccess = await EnsureCanAccessProfileAsync(
                tenantId,
                profileId,
                schedulableResourceId,
                siteId,
                ct
            );
            if (!profileAccess.IsSuccess)
                return profileAccess.Error;
        }
        else if (schedulableResourceId is { } orphanResource && orphanResource != Guid.Empty)
        {
            return NotFound();
        }
        else if (siteId is { } sId && sId != Guid.Empty)
        {
            hasAnyScope = true;
            if (!await _scope.HasTenantWideScopeAsync(tenantId, ct: ct))
            {
                var allowedSites = await _scope.GetAccessibleSiteIdsAsync(
                    tenantId,
                    [new OperationalScopeTarget(sId, Guid.Empty, Guid.Empty)],
                    ct
                );
                if (!allowedSites.Contains(sId))
                    return NotFound();
            }
        }

        if (!hasAnyScope)
        {
            return await _scope.HasTenantWideScopeAsync(tenantId, ct: ct)
                ? Result.Success()
                : NotFound();
        }

        return Result.Success();
    }

    private async Task<Result> EnsureCanAccessProfileAsync(
        Guid tenantId,
        Guid profileId,
        Guid? schedulableResourceId,
        Guid? requiredSiteId,
        CancellationToken ct
    )
    {
        if (_profiles is null)
            return NotFound();

        var profile = await _profiles.GetByIdAsync(tenantId, profileId, ct);
        if (
            !profile.IsSuccess
            || profile.Value.SiteId == Guid.Empty
            || profile.Value.FacilityId == Guid.Empty
            || (requiredSiteId.HasValue && profile.Value.SiteId != requiredSiteId.Value)
        )
            return NotFound();

        if (await _scope.HasTenantWideScopeAsync(tenantId, ct: ct))
            return Result.Success();

        // #58.2: Align OperationalScopeTarget.ResourceId with SchedulableResource.Id when known so TargetKind.Resource grants match.
        var effectiveResourceId = schedulableResourceId is { } r && r != Guid.Empty ? r : profileId;
        var allowed = await _scope.CanAccessAsync(
            tenantId,
            new OperationalScopeTarget(
                profile.Value.SiteId,
                profile.Value.FacilityId,
                effectiveResourceId
            ),
            ct
        );
        return allowed ? Result.Success() : NotFound();
    }

    private bool IsTenantContextValid(Guid tenantId)
    {
        if (tenantId == Guid.Empty)
            return false;

        var activeTenantId = _currentUser.EffectiveTenantId ?? _currentUser.TenantId;
        return activeTenantId.HasValue && activeTenantId.Value == tenantId;
    }

    private static CatalogPricingAccessibleScopeFilter EmptyFilter() =>
        new(
            false,
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>()
        );

    private static Result NotFound() =>
        Error.NotFound(ErrorCodes.NotFound, "Price record not found.");
}
