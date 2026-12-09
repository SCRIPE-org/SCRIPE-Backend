using Core.Application.Abstractions;
using Core.Application.Common;
using Finance.Domain.Entities;
using Microsoft.Extensions.DependencyInjection;

namespace Finance.Application.Authorization;

/// <summary>
/// Enforces Identity's operational-data-scope decisions for Finance primarily against
/// OrganizationCore coordinates (<c>BranchId</c>/<c>SiteId</c>/<c>DepartmentId</c>) and explicit
/// tenant-wide grants, using optional Venue <see cref="IFacilityResourceProfileReader"/> only as a
/// fallback when a resource profile is attached. Unscoped records fail closed unless tenant-wide
/// scope holds.
/// </summary>
public sealed partial class FinanceOperationalScopeGuard
{
    private readonly ICurrentUser _currentUser;
    private readonly IFacilityResourceProfileReader? _profiles;
    private readonly IOperationalScopeAccessResolver _scope;
    private readonly IDepartmentReader? _departments;

    [ActivatorUtilitiesConstructor]
    public FinanceOperationalScopeGuard(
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

    /// <summary>Compatibility constructor preserving existing positional test instantiation.</summary>
    public FinanceOperationalScopeGuard(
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
        Guid? facilityResourceProfileId,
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

    public Task<Result> EnsureCanAccessInvoiceHeaderAsync(
        Guid tenantId,
        CustomerInvoice invoice,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(invoice);
        return EnsureCanAccessScopeAsync(
            tenantId,
            invoice.BranchId,
            invoice.SiteId,
            invoice.DepartmentId,
            invoice.FacilityResourceProfileId,
            invoice.SchedulableResourceId,
            ct
        );
    }

    public Task<Result> EnsureCanAccessPaymentAsync(
        Guid tenantId,
        RecordedPayment payment,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(payment);
        return EnsureCanAccessScopeAsync(
            tenantId,
            payment.BranchId,
            payment.SiteId,
            payment.DepartmentId,
            payment.FacilityResourceProfileId,
            payment.SchedulableResourceId,
            ct
        );
    }

    public Task<Result> EnsureCanAccessLineAsync(
        Guid tenantId,
        CustomerInvoice invoice,
        CustomerInvoiceLine line,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(invoice);
        ArgumentNullException.ThrowIfNull(line);

        var effective = ResolveEffectiveLineScope(invoice, line);
        return EnsureCanAccessScopeAsync(
            tenantId,
            effective.BranchId,
            effective.SiteId,
            effective.DepartmentId,
            effective.FacilityResourceProfileId,
            effective.SchedulableResourceId,
            ct
        );
    }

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
}
