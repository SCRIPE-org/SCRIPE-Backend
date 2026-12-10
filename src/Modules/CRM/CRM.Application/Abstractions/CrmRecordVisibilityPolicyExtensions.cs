using CRM.Application.Authorization;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Abstractions;

/// <summary>
/// Convenience extensions allowing handlers injecting <see cref="ICrmRecordVisibilityPolicy"/>
/// to invoke per-action write enforcement seamlessly when implemented by <see cref="ICrmRecordActionPolicy"/>.
/// </summary>
public static class CrmRecordVisibilityPolicyExtensions
{
    public static Task<CrmActiveGrants> ResolveActiveGrantsForActionsAsync(
        this ICrmRecordVisibilityPolicy policy,
        Guid tenantId,
        Guid callerUserId,
        DateTime utcNow,
        IReadOnlyCollection<string> actionCodes,
        CrmGrantEntityType? targetEntityType = null,
        CancellationToken ct = default
    )
    {
        if (policy is ICrmRecordActionPolicy actionPolicy)
        {
            return actionPolicy.ResolveActiveGrantsForActionsAsync(
                tenantId,
                callerUserId,
                utcNow,
                actionCodes,
                targetEntityType,
                ct
            );
        }

        return policy.ResolveActiveGrantsAsync(
            tenantId,
            callerUserId,
            utcNow,
            targetEntityType,
            ct
        );
    }

    public static async Task<bool> CanPerformActionOnRecordAsync<TEntity>(
        this ICrmRecordVisibilityPolicy policy,
        TEntity record,
        Guid tenantId,
        Guid callerUserId,
        IReadOnlyCollection<Guid> callerAssignedTeamIds,
        DateTime utcNow,
        IReadOnlyCollection<string> actionCodes,
        CrmGrantEntityType? targetEntityType = null,
        CancellationToken ct = default
    )
        where TEntity : class, ICrmScopedRecord
    {
        if (policy is ICrmRecordActionPolicy actionPolicy)
        {
            return await actionPolicy.CanPerformActionOnRecordAsync(
                record,
                tenantId,
                callerUserId,
                callerAssignedTeamIds,
                utcNow,
                actionCodes,
                targetEntityType,
                ct
            );
        }

        if (
            await policy.CanViewRecordAsync(
                record,
                tenantId,
                callerUserId,
                callerAssignedTeamIds,
                utcNow,
                targetEntityType,
                ct
            )
        )
        {
            return true;
        }

        var grants = await policy.ResolveActiveGrantsAsync(
            tenantId,
            callerUserId,
            utcNow,
            targetEntityType,
            ct
        );
        return policy.IsVisible(record, tenantId, callerUserId, callerAssignedTeamIds, grants);
    }
}
