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
    }

    private Task<ScopePolicyDecision> EvaluateBulkScopePolicyAsync(
        Guid tenantId,
        int targetCount,
        string operation,
        CancellationToken ct
    )
    {
        if (targetCount == 0)
            return Task.FromResult(ScopePolicyDecision.DenyAll);

        return EvaluateScopePolicyAsync(
            tenantId,
            "OperationalScopeTargetSet",
            tenantId.ToString(),
            $"{{\"tenantId\":\"{tenantId}\",\"targetCount\":{targetCount},\"operation\":\"{operation}\"}}",
            ct
        );
    }

    private async Task<ScopePolicyDecision> EvaluateScopePolicyAsync(
        Guid tenantId,
        string auditEntityType,
        string auditEntityId,
        string auditMetadata,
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

        if (_currentUser.HasPermissionForTenant(OverridePermission, tenantId))
        {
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

        return ScopePolicyDecision.CheckGrants;
    }
}
