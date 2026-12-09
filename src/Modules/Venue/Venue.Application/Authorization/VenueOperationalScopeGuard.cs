using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Venue.Domain.Entities;

namespace Venue.Application.Authorization;

/// <summary>
/// Enforces the Venue operational data scope for an already-authoritative RSB resource.
/// RSB owns the resource lookup; Facility Operations supplies only hierarchy facts through its
/// neutral reader; Identity resolves grants and policy through a Core abstraction.
/// </summary>
public class VenueOperationalScopeGuard
{
    private readonly ICurrentUser _currentUser;
    private readonly IFacilityResourceProfileReader _profiles;
    private readonly IOperationalScopeAccessResolver _scope;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="VenueOperationalScopeGuard"/>.
    /// </summary>
    public VenueOperationalScopeGuard(
        ICurrentUser currentUser,
        IFacilityResourceProfileReader profiles,
        IOperationalScopeAccessResolver scope,
        ILocalizer localizer
    )
    {
        _currentUser = currentUser;
        _profiles = profiles;
        _scope = scope;
        _l = localizer;
    }

    /// <summary>
    /// Uses NotFound for an inaccessible target so a direct ID call cannot distinguish a
    /// same-tenant-but-out-of-scope resource from an absent one. Passes <see cref="SchedulableResource.Id"/>
    /// as the canonical resource coordinate alongside its Facility/Site coordinates (OSEC-06).
    /// </summary>
    public virtual Task<Result> EnsureCanAccessAsync(
        SchedulableResource resource,
        CancellationToken ct = default
    )
    {
        if (
            !_currentUser.EffectiveTenantId.HasValue
            || resource.TenantId != _currentUser.EffectiveTenantId.Value
        )
        {
            return Task.FromResult(NotFound());
        }

        Guid? schedulableResourceId = resource.Id != Guid.Empty ? resource.Id : null;
        return EnsureCanAccessTargetAsync(
            _currentUser.EffectiveTenantId.Value,
            resource.FacilityResourceProfileId,
            schedulableResourceId,
            ct
        );
    }

    /// <summary>
    /// Resolves a Facility Operations resource profile to its authoritative Site/Facility path.
    /// </summary>
    public virtual Task<Result> EnsureCanAccessFacilityProfileAsync(
        Guid tenantId,
        Guid facilityResourceProfileId,
        CancellationToken ct = default
    ) =>
        EnsureCanAccessTargetAsync(
            tenantId,
            facilityResourceProfileId,
            schedulableResourceId: null,
            ct
        );

    private async Task<Result> EnsureCanAccessTargetAsync(
        Guid tenantId,
        Guid facilityResourceProfileId,
        Guid? schedulableResourceId,
        CancellationToken ct
    )
    {
        var profile = await _profiles.GetByIdAsync(tenantId, facilityResourceProfileId, ct);
        if (
            !profile.IsSuccess
            || profile.Value.FacilityId == Guid.Empty
            || profile.Value.SiteId == Guid.Empty
        )
        {
            return NotFound();
        }

        var allowed = await _scope.CanAccessAsync(
            tenantId,
            new OperationalScopeTarget(
                profile.Value.SiteId,
                profile.Value.FacilityId,
                schedulableResourceId ?? facilityResourceProfileId
            ),
            ct
        );
        return allowed ? Result.Success() : NotFound();
    }

    private Result NotFound() =>
        Error.NotFound(ErrorCodes.NotFound, _l.NotFound("schedulableResource"));
}
