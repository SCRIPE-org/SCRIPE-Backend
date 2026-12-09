using System.Linq.Expressions;
using CRM.Application.Authorization;
using CRM.Application.DTOs;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Abstractions;

/// <summary>
/// Server-authoritative enforcement contract for Option D (D4/B-v2) Bound Grant record visibility
/// combined with Section 2B Mandatory Restricted Pipeline ACL gates.
/// Applied uniformly across leads, opportunities, accounts, contacts, and activities.
/// </summary>
public interface ICrmRecordVisibilityPolicy
{
    /// <summary>
    /// Builds a SQL-composable LINQ expression enforcing Bound Grant DNF visibility and mandatory
    /// restricted-pipeline gates on <see cref="IQueryable{TEntity}"/>.
    /// </summary>
    Expression<Func<TEntity, bool>> BuildVisibilityPredicate<TEntity>(
        Guid tenantId,
        Guid callerUserId,
        IReadOnlyCollection<Guid> callerAssignedTeamIds,
        CrmActiveGrants activeGrants
    )
        where TEntity : class, ICrmScopedRecord;

    /// <summary>
    /// In-memory evaluation of Bound Grant visibility and mandatory restricted-pipeline gates
    /// for a single CRM record.
    /// </summary>
    bool IsVisible<TEntity>(
        TEntity record,
        Guid tenantId,
        Guid callerUserId,
        IReadOnlyCollection<Guid> callerAssignedTeamIds,
        CrmActiveGrants activeGrants
    )
        where TEntity : class, ICrmScopedRecord;

    /// <summary>
    /// Resolves effective Bound Grants, OrganizationCore team memberships, HRMS reporting lines,
    /// active non-expired <c>CrmRecordManagerGrant</c> rows, and mandatory restricted pipeline ACLs
    /// for the caller within the bound tenant.
    /// </summary>
    Task<CrmActiveGrants> ResolveActiveGrantsAsync(
        Guid tenantId,
        Guid callerUserId,
        DateTime utcNow,
        CrmGrantEntityType? targetEntityType = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// High-level single record check combining grant resolution and visibility evaluation.
    /// </summary>
    Task<bool> CanViewRecordAsync<TEntity>(
        TEntity record,
        Guid tenantId,
        Guid callerUserId,
        IReadOnlyCollection<Guid> callerAssignedTeamIds,
        DateTime utcNow,
        CrmGrantEntityType? targetEntityType = null,
        CancellationToken ct = default
    )
        where TEntity : class, ICrmScopedRecord;

    /// <summary>
    /// Resolves the caller's effective access scope summary for workspace UI badges and adaptive filters.
    /// </summary>
    Task<CrmAccessScopeSummaryDto> ResolveAccessScopeSummaryAsync(
        Guid tenantId,
        Guid callerUserId,
        DateTime utcNow,
        CrmGrantEntityType? targetEntityType = null,
        CancellationToken ct = default
    );
}
