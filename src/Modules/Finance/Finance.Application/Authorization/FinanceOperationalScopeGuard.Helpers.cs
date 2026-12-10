using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Enums;
using Finance.Domain.Entities;

namespace Finance.Application.Authorization;

public sealed partial class FinanceOperationalScopeGuard
{
    public static EffectiveScopeCoordinates ResolveEffectiveLineScope(
        CustomerInvoice invoice,
        CustomerInvoiceLine line
    )
    {
        var lineHasOwnScope =
            line.BranchId.HasValue
            || line.SiteId.HasValue
            || line.DepartmentId.HasValue
            || line.FacilityResourceProfileId.HasValue
            || invoice.ScopeLevel == OperationalScopeLevel.Consolidated;

        if (lineHasOwnScope)
        {
            return new EffectiveScopeCoordinates(
                line.BranchId,
                line.SiteId,
                line.DepartmentId,
                line.FacilityResourceProfileId,
                line.FacilityResourceProfileId.HasValue ? invoice.SchedulableResourceId : null
            );
        }

        return new EffectiveScopeCoordinates(
            invoice.BranchId,
            invoice.SiteId,
            invoice.DepartmentId,
            invoice.FacilityResourceProfileId,
            invoice.SchedulableResourceId
        );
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

        // Align OperationalScopeTarget.ResourceId with SchedulableResource.Id when known so
        // TargetKind.Resource grants match VenueOperationalScopeOwnershipVerifier consistently.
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

    private static Error NotFoundError() =>
        Error.NotFound(ErrorCodes.NotFound, "Finance record not found.");

    private static Result NotFound() => NotFoundError();
}

/// <summary>
/// Resolved effective scope coordinates for an invoice line (own line scope, or inherited from
/// a non-consolidated invoice header).
/// </summary>
public readonly record struct EffectiveScopeCoordinates(
    Guid? BranchId,
    Guid? SiteId,
    Guid? DepartmentId,
    Guid? FacilityResourceProfileId,
    Guid? SchedulableResourceId
);
