using Core.Application.Abstractions;
using Core.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Identity-owned evaluation of the durable Venue operational scope policy.
/// It deliberately receives hierarchy coordinates from the owning operational modules instead
/// of reaching into their persistence.
/// </summary>
public sealed class OperationalScopeAccessResolver : IOperationalScopeAccessResolver
{
    private const string OverridePermission = "venue.scope.override";

    private readonly ICurrentUser _currentUser;
    private readonly ITenantRepository _tenants;
    private readonly IAdminRepository _admins;
    private readonly IOperationalScopeGrantRepository _grants;
    private readonly IAuditService _audit;

    public OperationalScopeAccessResolver(
        ICurrentUser currentUser,
        ITenantRepository tenants,
        IAdminRepository admins,
        IOperationalScopeGrantRepository grants,
        IAuditService audit)
    {
        _currentUser = currentUser;
        _tenants = tenants;
        _admins = admins;
        _grants = grants;
        _audit = audit;
    }

    public async Task<bool> CanAccessAsync(
        Guid tenantId,
        OperationalScopeTarget target,
        CancellationToken ct = default)
    {
        if (!_currentUser.Id.HasValue || !_currentUser.IsAdmin)
        {
            return false;
        }

        // Do not allow a guessed target from another tenant to become accessible merely because
        // an admin has a stale/incorrect grant. The system-protected break-glass identity retains
        // its established platform semantics.
        if (!_currentUser.IsSystemProtectedAdmin && !_currentUser.CanAccessTenant(tenantId))
        {
            return false;
        }

        if (_currentUser.IsSystemProtectedAdmin)
        {
            return true;
        }

        var tenant = await _tenants.GetByIdWithSettingsAsync(tenantId, ct);
        if (tenant is null || tenant.IsDeleted)
        {
            return false;
        }

        if (tenant.Settings?.VenueOperatorScopeMode != VenueOperatorScopeMode.Restricted)
        {
            return true;
        }

        var owner = await _admins.GetProtectedAdminAsync(tenantId, ct);
        if (owner?.Id == _currentUser.Id.Value)
        {
            return true;
        }

        if (_currentUser.HasPermission(OverridePermission))
        {
            await _audit.WriteLogAsync(
                new AuditLog
                {
                    EventType = "VenueOperationalScopeOverrideUsed",
                    EntityType = "OperationalScopeTarget",
                    EntityId = target.ResourceId.ToString(),
                    Metadata = $"{{\"tenantId\":\"{tenantId}\",\"siteId\":\"{target.SiteId}\",\"facilityId\":\"{target.FacilityId}\"}}",
                    UserId = _currentUser.Id,
                    Username = _currentUser.Username,
                    IsAdmin = true,
                    Timestamp = DateTime.UtcNow,
                },
                ct);
            return true;
        }

        var grants = await _grants.GetActiveForAdminAndTenantAsync(
            _currentUser.Id.Value, tenantId, ct);

        return grants.Any(grant =>
            (grant.TargetKind == OperationalScopeTargetKind.Site && grant.TargetId == target.SiteId)
            || (grant.TargetKind == OperationalScopeTargetKind.Facility && grant.TargetId == target.FacilityId)
            || (grant.TargetKind == OperationalScopeTargetKind.Resource && grant.TargetId == target.ResourceId));
    }
}
