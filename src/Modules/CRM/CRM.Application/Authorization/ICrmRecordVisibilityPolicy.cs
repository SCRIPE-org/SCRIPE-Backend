using System.Linq.Expressions;
using CRM.Domain.Common;

namespace CRM.Application.Authorization;

/// <summary>
/// Resolved active manager grants for an ambient caller and tenant.
/// </summary>
public sealed record CrmActiveGrants(
    IReadOnlySet<Guid> GrantedTeamIds,
    IReadOnlySet<Guid> GrantedOwnerUserIds,
    IReadOnlySet<Guid> GrantedRecordIds)
{
    public static readonly CrmActiveGrants Empty = new(
        new HashSet<Guid>(),
        new HashSet<Guid>(),
        new HashSet<Guid>());
}

/// <summary>
/// Core enforcement contract for D4/B object, team, and manager grant record visibility.
/// Applied uniformly across leads, accounts, contacts, and opportunities.
/// Zero read_all or tenant-wide escape paths exist.
/// </summary>
public interface ICrmRecordVisibilityPolicy
{
    /// <summary>
    /// Builds a SQL-composable LINQ expression enforcing D4/B 3-scope visibility on IQueryable.
    /// Row r is visible iff:
    /// 1. r.OwnerUserId == callerUserId (Owner)
    /// 2. r.OwnerTeamId != null && (callerAssignedTeamIds.Contains(r.OwnerTeamId.Value) || grantedTeamIds.Contains(r.OwnerTeamId.Value)) (Team / Manager Team Grant)
    /// 3. r.OwnerUserId != null && grantedOwnerUserIds.Contains(r.OwnerUserId.Value) (Manager OwnerUser Grant)
    /// 4. grantedRecordIds.Contains(r.Id) (Manager Individual Record Grant)
    /// </summary>
    Expression<Func<TEntity, bool>> BuildVisibilityPredicate<TEntity>(
        Guid tenantId,
        Guid callerUserId,
        IReadOnlyCollection<Guid> callerAssignedTeamIds,
        CrmActiveGrants activeGrants)
        where TEntity : class, ICrmScopedRecord;

    /// <summary>
    /// In-memory evaluation of D4/B 3-scope visibility for a single record.
    /// </summary>
    bool IsVisible<TEntity>(
        TEntity record,
        Guid tenantId,
        Guid callerUserId,
        IReadOnlyCollection<Guid> callerAssignedTeamIds,
        CrmActiveGrants activeGrants)
        where TEntity : class, ICrmScopedRecord;

    /// <summary>
    /// Resolves active non-expired, non-revoked CrmRecordManagerGrant sets for the caller.
    /// Filters individual Record grants by targetEntityType when provided.
    /// </summary>
    Task<CrmActiveGrants> ResolveActiveGrantsAsync(
        Guid tenantId,
        Guid callerUserId,
        DateTime utcNow,
        CRM.Domain.Enums.CrmGrantEntityType? targetEntityType = null,
        CancellationToken ct = default);

    /// <summary>
    /// High-level single record check combining grant resolution and visibility evaluation.
    /// </summary>
    Task<bool> CanViewRecordAsync<TEntity>(
        TEntity record,
        Guid tenantId,
        Guid callerUserId,
        IReadOnlyCollection<Guid> callerAssignedTeamIds,
        DateTime utcNow,
        CRM.Domain.Enums.CrmGrantEntityType? targetEntityType = null,
        CancellationToken ct = default)
        where TEntity : class, ICrmScopedRecord;
}
