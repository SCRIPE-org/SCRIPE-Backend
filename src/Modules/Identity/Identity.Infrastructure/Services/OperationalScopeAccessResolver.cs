using Core.Application.Abstractions;
using Core.Application.Abstractions.Personnel;
using Core.Domain.Entities;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Identity-owned evaluation of the durable Venue operational scope policy.
/// Deliberately receives hierarchy coordinates from the owning operational modules instead
/// of reaching into their persistence.
/// </summary>
public sealed partial class OperationalScopeAccessResolver : IOperationalScopeAccessResolver
{
    private const string OverridePermission = "venue.scope.override";

    private readonly ICurrentUser _currentUser;
    private readonly ITenantRepository _tenants;
    private readonly IAdminRepository _admins;
    private readonly IOperationalScopeGrantRepository _grants;
    private readonly IAuditService _audit;
    private readonly IStaffReader? _staffReader;
    private readonly IEnumerable<IOperationalScopeTargetOwnershipVerifier>? _ownershipVerifiers;
    private readonly IPersonnelDirectoryReader? _personnelReader;
    private readonly bool _hasPersonnelSources;

    /// <summary>
    /// Initializes a new instance of the <see cref="OperationalScopeAccessResolver"/> class.
    /// </summary>
    public OperationalScopeAccessResolver(
        ICurrentUser currentUser,
        ITenantRepository tenants,
        IAdminRepository admins,
        IOperationalScopeGrantRepository grants,
        IAuditService audit,
        IStaffReader? staffReader = null,
        IEnumerable<IOperationalScopeTargetOwnershipVerifier>? ownershipVerifiers = null,
        IPersonnelDirectoryReader? personnelReader = null,
        IEnumerable<IPersonnelDirectorySource>? personnelSources = null
    )
    {
        _currentUser = currentUser;
        _tenants = tenants;
        _admins = admins;
        _grants = grants;
        _audit = audit;
        _staffReader = staffReader;
        _ownershipVerifiers = ownershipVerifiers;
        _personnelReader = personnelReader;
        _hasPersonnelSources = personnelSources?.Any() == true;
    }

    /// <inheritdoc />
    public async Task<bool> CanAccessAsync(
        Guid tenantId,
        OperationalScopeTarget target,
        CancellationToken ct = default
    )
    {
        var decision = await EvaluateScopePolicyAsync(
            tenantId,
            "OperationalScopeTarget",
            target.ResourceId.ToString(),
            $"{{\"tenantId\":\"{tenantId}\",\"siteId\":\"{target.SiteId}\",\"facilityId\":\"{target.FacilityId}\"}}",
            ct
        );

        if (decision != ScopePolicyDecision.CheckGrants)
            return decision == ScopePolicyDecision.AllowAll;

        var utcNow = DateTime.UtcNow;
        var grants = await _grants.GetActiveForAdminAndTenantAsync(
            _currentUser.Id!.Value,
            tenantId,
            ct
        );

        return grants.Any(grant =>
            IsGrantEffective(grant, utcNow)
            && (
                (
                    grant.TargetKind == OperationalScopeTargetKind.Site
                    && grant.TargetId == target.SiteId
                )
                || (
                    grant.TargetKind == OperationalScopeTargetKind.Facility
                    && grant.TargetId == target.FacilityId
                )
                || (
                    grant.TargetKind == OperationalScopeTargetKind.Resource
                    && grant.TargetId == target.ResourceId
                )
            )
        );
    }

    /// <inheritdoc />
    public async Task<IReadOnlyCollection<Guid>> GetAccessibleResourceIdsAsync(
        Guid tenantId,
        IReadOnlyCollection<OperationalScopeTarget> targets,
        CancellationToken ct = default
    )
    {
        var distinctTargets = DistinctById(targets, t => t.ResourceId);
        var decision = await EvaluateBulkScopePolicyAsync(
            tenantId,
            distinctTargets,
            static t => t.ResourceId,
            "bulk-read",
            ct
        );
        if (decision != ScopePolicyDecision.CheckGrants)
        {
            return decision == ScopePolicyDecision.AllowAll
                ? distinctTargets.Select(t => t.ResourceId).ToArray()
                : [];
        }

        var utcNow = DateTime.UtcNow;
        var grants = await _grants.GetActiveForAdminAndTenantAsync(
            _currentUser.Id!.Value,
            tenantId,
            ct
        );
        return distinctTargets
            .Where(target =>
                grants.Any(grant =>
                    IsGrantEffective(grant, utcNow)
                    && (
                        (
                            grant.TargetKind == OperationalScopeTargetKind.Site
                            && grant.TargetId == target.SiteId
                        )
                        || (
                            grant.TargetKind == OperationalScopeTargetKind.Facility
                            && grant.TargetId == target.FacilityId
                        )
                        || (
                            grant.TargetKind == OperationalScopeTargetKind.Resource
                            && grant.TargetId == target.ResourceId
                        )
                    )
                )
            )
            .Select(target => target.ResourceId)
            .ToArray();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyCollection<Guid>> GetAccessibleFacilityIdsAsync(
        Guid tenantId,
        IReadOnlyCollection<OperationalScopeTarget> targets,
        CancellationToken ct = default
    )
    {
        var distinctTargets = DistinctById(targets, t => t.FacilityId);
        var decision = await EvaluateBulkScopePolicyAsync(
            tenantId,
            distinctTargets,
            static t => t.FacilityId,
            "bulk-read-facilities",
            ct
        );
        if (decision != ScopePolicyDecision.CheckGrants)
        {
            return decision == ScopePolicyDecision.AllowAll
                ? distinctTargets.Select(t => t.FacilityId).ToArray()
                : [];
        }

        var utcNow = DateTime.UtcNow;
        var grants = await _grants.GetActiveForAdminAndTenantAsync(
            _currentUser.Id!.Value,
            tenantId,
            ct
        );
        return distinctTargets
            .Where(target =>
                grants.Any(grant =>
                    IsGrantEffective(grant, utcNow)
                    && (
                        (
                            grant.TargetKind == OperationalScopeTargetKind.Site
                            && grant.TargetId == target.SiteId
                        )
                        || (
                            grant.TargetKind == OperationalScopeTargetKind.Facility
                            && grant.TargetId == target.FacilityId
                        )
                    )
                )
            )
            .Select(target => target.FacilityId)
            .ToArray();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyCollection<Guid>> GetAccessibleSiteIdsAsync(
        Guid tenantId,
        IReadOnlyCollection<OperationalScopeTarget> targets,
        CancellationToken ct = default
    )
    {
        var distinctTargets = DistinctById(targets, t => t.SiteId);
        var decision = await EvaluateBulkScopePolicyAsync(
            tenantId,
            distinctTargets,
            static t => t.SiteId,
            "bulk-read-sites",
            ct
        );
        if (decision != ScopePolicyDecision.CheckGrants)
        {
            return decision == ScopePolicyDecision.AllowAll
                ? distinctTargets.Select(t => t.SiteId).ToArray()
                : [];
        }

        var utcNow = DateTime.UtcNow;
        var grants = await _grants.GetActiveForAdminAndTenantAsync(
            _currentUser.Id!.Value,
            tenantId,
            ct
        );
        return distinctTargets
            .Where(target =>
                grants.Any(grant =>
                    IsGrantEffective(grant, utcNow)
                    && grant.TargetKind == OperationalScopeTargetKind.Site
                    && grant.TargetId == target.SiteId
                )
            )
            .Select(target => target.SiteId)
            .ToArray();
    }

    private static bool IsGrantEffective(OperationalScopeGrant grant, DateTime utcNow) =>
        !grant.IsDeleted
        && !grant.IsRevoked
        && grant.GrantedAt <= utcNow
        && (!grant.ExpiresAt.HasValue || grant.ExpiresAt.Value > utcNow);

    private static OperationalScopeTarget[] DistinctById(
        IReadOnlyCollection<OperationalScopeTarget> targets,
        Func<OperationalScopeTarget, Guid> idSelector
    ) =>
        targets
            .Where(target => idSelector(target) != Guid.Empty)
            .GroupBy(idSelector)
            .Select(group => group.First())
            .ToArray();
}
