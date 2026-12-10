using CRM.Application.Authorization;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Abstractions;

/// <summary>
/// Per-action Bound Grant enforcement contract for write and lifecycle operations (e.g.
/// <c>crm.opportunities.update</c>, <c>crm.opportunities.stage</c>, <c>crm.records.assign</c>).
/// Ensures a caller holding broader read scope (such as <c>tenant_all</c>) cannot mutate records
/// outside their explicit write action's <c>RecordScope</c>.
/// </summary>
public interface ICrmRecordActionPolicy
{
    /// <summary>
    /// Resolves effective Bound Grants strictly for the specified action permission code(s)
    /// without bleeding broader read-only scopes into write operations.
    /// </summary>
    Task<CrmActiveGrants> ResolveActiveGrantsForActionsAsync(
        Guid tenantId,
        Guid callerUserId,
        DateTime utcNow,
        IReadOnlyCollection<string> actionCodes,
        CrmGrantEntityType? targetEntityType = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Evaluates whether the caller can perform the specified write/lifecycle action(s) on
    /// <paramref name="record"/> under Bound Grant DNF and mandatory restricted pipeline ACLs.
    /// </summary>
    Task<bool> CanPerformActionOnRecordAsync<TEntity>(
        TEntity record,
        Guid tenantId,
        Guid callerUserId,
        IReadOnlyCollection<Guid> callerAssignedTeamIds,
        DateTime utcNow,
        IReadOnlyCollection<string> actionCodes,
        CrmGrantEntityType? targetEntityType = null,
        CancellationToken ct = default
    )
        where TEntity : class, ICrmScopedRecord;
}
