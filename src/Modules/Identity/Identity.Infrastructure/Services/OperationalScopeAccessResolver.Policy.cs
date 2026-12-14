using Core.Application.Abstractions;
using Core.Domain.Entities;
using Identity.Domain.Enums;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Tenant-level operational scope policy evaluation helpers for <see cref="OperationalScopeAccessResolver"/>.
/// </summary>
public sealed partial class OperationalScopeAccessResolver
{
    private enum ScopePolicyDecision
    {
        AllowAll,
        DenyAll,
        CheckGrants,
        UseOverride,
    }

    private async Task<ScopePolicyDecision> EvaluateBulkScopePolicyAsync(
        Guid tenantId,
        OperationalScopeTarget[] distinctTargets,
        Func<OperationalScopeTarget, Guid> entityIdSelector,
        string operation,
        CancellationToken ct
    )
    {
        if (distinctTargets.Length == 0)
            return ScopePolicyDecision.DenyAll;

        var decision = await EvaluateScopePolicyCoreAsync(tenantId, ct);
        if (decision != ScopePolicyDecision.UseOverride)
            return decision;

        var utcNow = DateTime.UtcNow;
        foreach (var target in distinctTargets)
        {
            await _audit.WriteLogAsync(
                new AuditLog
                {
                    EventType = "VenueOperationalScopeOverrideUsed",
                    EntityType = "OperationalScopeTarget",
                    EntityId = entityIdSelector(target).ToString(),
                    Metadata =
                        $"{{\"tenantId\":\"{tenantId}\",\"siteId\":\"{target.SiteId}\",\"facilityId\":\"{target.FacilityId}\",\"operation\":\"{operation}\"}}",
                    UserId = _currentUser.Id,
                    Username = _currentUser.Username,
                    IsAdmin = true,
                    Timestamp = utcNow,
                },
                ct
            );
        }

        return ScopePolicyDecision.AllowAll;
    }

    private async Task<ScopePolicyDecision> EvaluateScopePolicyAsync(
        Guid tenantId,
        string auditEntityType,
        string auditEntityId,
        string auditMetadata,
        CancellationToken ct
    )
    {
        var decision = await EvaluateScopePolicyCoreAsync(tenantId, ct);
        if (decision != ScopePolicyDecision.UseOverride)
            return decision;

        await _audit.WriteLogAsync(
            new AuditLog
            {
                EventType = "VenueOperationalScopeOverrideUsed",
                EntityType = auditEntityType,
                EntityId = auditEntityId,
                Metadata = auditMetadata,
                UserId = _currentUser.Id,
                Username = _currentUser.Username,
                IsAdmin = true,
                Timestamp = DateTime.UtcNow,
            },
            ct
        );

        return ScopePolicyDecision.AllowAll;
    }

    private async Task<ScopePolicyDecision> EvaluateScopePolicyCoreAsync(
        Guid tenantId,
        CancellationToken ct
    )
    {
        if (tenantId == Guid.Empty || !_currentUser.Id.HasValue || !_currentUser.IsAdmin)
            return ScopePolicyDecision.DenyAll;

        if (_currentUser.IsSystemProtectedAdmin && !_currentUser.IsPersonalAccessToken)
            return ScopePolicyDecision.AllowAll;

        if (!_currentUser.CanAccessTenant(tenantId))
            return ScopePolicyDecision.DenyAll;

        var tenant = await _tenants.GetByIdWithSettingsAsync(tenantId, ct);
        if (tenant is null || tenant.IsDeleted || !tenant.IsActive || tenant.IsSuspended)
            return ScopePolicyDecision.DenyAll;

        if (tenant.Settings?.VenueOperatorScopeMode != VenueOperatorScopeMode.Restricted)
            return ScopePolicyDecision.AllowAll;

        if (!_currentUser.IsMembershipContext && !_currentUser.IsPersonalAccessToken)
        {
            var owner = await _admins.GetProtectedAdminAsync(tenantId, ct);
            if (owner?.Id == _currentUser.Id.Value)
                return ScopePolicyDecision.AllowAll;
        }

        return _currentUser.HasPermissionForTenant(OverridePermission, tenantId)
            ? ScopePolicyDecision.UseOverride
            : ScopePolicyDecision.CheckGrants;
    }
}
