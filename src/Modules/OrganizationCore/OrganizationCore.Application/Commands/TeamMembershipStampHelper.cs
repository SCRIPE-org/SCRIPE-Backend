using Core.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Executes best-effort post-commit operational-scope stamp invalidation for team membership writes
/// without hiding committed results; durable reconciliation is backed by <c>TeamMembershipScopeChangedEvent</c>.
/// </summary>
internal static class TeamMembershipStampHelper
{
    internal static async Task TryBumpOperationalScopeStampAsync(
        IOperationalScopeCacheStampService? scopeCacheStamp,
        Guid adminId,
        Guid tenantId,
        ILogger? logger
    )
    {
        if (scopeCacheStamp is null || adminId == Guid.Empty || tenantId == Guid.Empty)
        {
            return;
        }

        try
        {
            await scopeCacheStamp.BumpAsync(adminId, tenantId, CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger?.LogWarning(
                ex,
                "Transient operational-scope stamp bump failure after TeamMembership commit for Admin {AdminId} in Tenant {TenantId}; durable Outbox replay will reconcile.",
                adminId,
                tenantId
            );
        }
    }
}
