using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;

namespace CatalogPricing.Application.Authorization;

/// <summary>Enforces Identity's operational-data-scope decision using Facility-owned hierarchy
/// coordinates. CatalogPricing never reads Facility or RSB persistence directly.</summary>
/// <summary>
/// Represents the CatalogPricingOperationalScopeGuard type.
/// </summary>
public sealed class CatalogPricingOperationalScopeGuard(
    ICurrentUser currentUser,
    IFacilityResourceProfileReader profiles,
    IOperationalScopeAccessResolver scope
)
{
    public async Task<Result> EnsureCanAccessAsync(
        Guid tenantId,
        Guid facilityResourceProfileId,
        CancellationToken ct
    )
    {
        if (
            !currentUser.EffectiveTenantId.HasValue
            || currentUser.EffectiveTenantId.Value != tenantId
        )
            return NotFound();

        var profile = await profiles.GetByIdAsync(tenantId, facilityResourceProfileId, ct);
        if (
            !profile.IsSuccess
            || profile.Value.SiteId == Guid.Empty
            || profile.Value.FacilityId == Guid.Empty
        )
            return NotFound();

        var allowed = await scope.CanAccessAsync(
            tenantId,
            new OperationalScopeTarget(
                profile.Value.SiteId,
                profile.Value.FacilityId,
                facilityResourceProfileId
            ),
            ct
        );
        return allowed ? Result.Success() : NotFound();
    }

    private static Result NotFound() =>
        Error.NotFound(ErrorCodes.NotFound, "Price record not found.");
}
