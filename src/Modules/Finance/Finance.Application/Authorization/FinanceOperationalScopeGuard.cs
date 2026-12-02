using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;

namespace Finance.Application.Authorization;

/// <summary>
/// Venue money records may be linked to a Facility Operations resource profile. Finance does not
/// read Facility or Booking persistence; it consumes the neutral Core hierarchy/scope contracts.
/// </summary>
public sealed class FinanceOperationalScopeGuard
{
    private readonly ICurrentUser _currentUser;
    private readonly IFacilityResourceProfileReader _profiles;
    private readonly IOperationalScopeAccessResolver _scope;

    public FinanceOperationalScopeGuard(
        ICurrentUser currentUser,
        IFacilityResourceProfileReader profiles,
        IOperationalScopeAccessResolver scope
    )
    {
        _currentUser = currentUser;
        _profiles = profiles;
        _scope = scope;
    }

    public async Task<Result> EnsureCanAccessAsync(
        Guid tenantId,
        Guid? facilityResourceProfileId,
        CancellationToken ct
    )
    {
        if (
            !_currentUser.EffectiveTenantId.HasValue
            || _currentUser.EffectiveTenantId.Value != tenantId
        )
        {
            return NotFound();
        }

        if (!facilityResourceProfileId.HasValue)
        {
            return Result.Success();
        }

        var profile = await _profiles.GetByIdAsync(tenantId, facilityResourceProfileId.Value, ct);
        if (
            !profile.IsSuccess
            || profile.Value.SiteId == Guid.Empty
            || profile.Value.FacilityId == Guid.Empty
        )
        {
            return NotFound();
        }

        var allowed = await _scope.CanAccessAsync(
            tenantId,
            new OperationalScopeTarget(
                profile.Value.SiteId,
                profile.Value.FacilityId,
                facilityResourceProfileId.Value
            ),
            ct
        );

        return allowed ? Result.Success() : NotFound();
    }

    /// <summary>
    /// Resolves the caller's allowed Facility Operations profile ids for a Finance list before
    /// the Finance repository counts or pages. Records without an operational-resource link
    /// remain tenant-level Finance records and are intentionally handled by the repository.
    /// </summary>
    public async Task<IReadOnlyCollection<Guid>> GetAccessibleProfileIdsAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> candidateProfileIds,
        CancellationToken ct
    )
    {
        if (
            !_currentUser.EffectiveTenantId.HasValue
            || _currentUser.EffectiveTenantId.Value != tenantId
            || candidateProfileIds.Count == 0
        )
        {
            return Array.Empty<Guid>();
        }

        var profileTargets = await _profiles.GetOperationalScopeTargetsAsync(
            tenantId,
            candidateProfileIds,
            ct
        );
        if (profileTargets.Count == 0)
        {
            return Array.Empty<Guid>();
        }

        return await _scope.GetAccessibleResourceIdsAsync(
            tenantId,
            profileTargets
                .Select(target => new OperationalScopeTarget(
                    target.SiteId,
                    target.FacilityId,
                    target.FacilityResourceProfileId
                ))
                .ToArray(),
            ct
        );
    }

    private static Result NotFound() =>
        Error.NotFound(ErrorCodes.NotFound, "Finance record not found.");
}
