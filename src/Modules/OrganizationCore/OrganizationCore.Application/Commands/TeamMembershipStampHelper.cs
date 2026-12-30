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
        Guid userId,
        Guid tenantId,
        ILogger? logger
    )
    {
        if (scopeCacheStamp is null || userId == Guid.Empty || tenantId == Guid.Empty)
        {
            return;
        }

        try
        {
            await scopeCacheStamp.BumpAsync(userId, tenantId, CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger?.LogWarning(
                ex,
                "Transient operational-scope stamp bump failure after TeamMembership commit for User {UserId} in Tenant {TenantId}; durable Outbox replay will reconcile.",
                userId,
                tenantId
            );
        }
    }
}
