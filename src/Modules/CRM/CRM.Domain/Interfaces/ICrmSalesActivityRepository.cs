using System.Linq.Expressions;
using Core.Domain.Abstractions;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Domain.Interfaces;

/// <summary>
/// Append-only repository interface for CRM Sales Activities.
/// Excludes <c>Update</c> and <c>Delete</c> mutations from the domain contract while enforcing chronological
/// interaction tracking without cross-module physical dependencies (D5/B).
/// </summary>
public interface ICrmSalesActivityRepository : IReadRepository<CrmSalesActivity, Guid>
{
    /// <summary>
    /// Appends a new immutable sales activity record to the timeline.
    /// </summary>
    Task<CrmSalesActivity> AddAsync(CrmSalesActivity entity, CancellationToken ct = default);

    /// <summary>
    /// Gets a paged list of activities filtered by parent entity and activity classification.
    /// </summary>
    /// <param name="page">Page index (1-based).</param>
    /// <param name="pageSize">Number of items per page.</param>
    /// <param name="leadId">Optional parent Lead identifier.</param>
    /// <param name="accountId">Optional parent Commercial Account identifier.</param>
    /// <param name="opportunityId">Optional parent Opportunity identifier.</param>
    /// <param name="activityKind">Optional activity kind classification filter.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Paged tuple containing matched sales activities and total record count.</returns>
    Task<(IReadOnlyList<CrmSalesActivity> Items, int TotalCount)> GetPagedActivitiesAsync(
        int page,
        int pageSize,
        Guid? leadId = null,
        Guid? accountId = null,
        Guid? opportunityId = null,
        SalesActivityKind? activityKind = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Gets a paged list of activities with allowlisted server-side sorting.
    /// </summary>
    Task<(IReadOnlyList<CrmSalesActivity> Items, int TotalCount)> GetPagedActivitiesAsync(
        int page,
        int pageSize,
        Guid? leadId,
        Guid? accountId,
        Guid? opportunityId,
        SalesActivityKind? activityKind,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) =>
        GetPagedActivitiesAsync(page, pageSize, leadId, accountId, opportunityId, activityKind, ct);

    /// <summary>
    /// Retrieves all chronological activities attached to a specific parent entity.
    /// </summary>
    /// <param name="leadId">Optional parent Lead identifier.</param>
    /// <param name="accountId">Optional parent Account identifier.</param>
    /// <param name="opportunityId">Optional parent Opportunity identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Chronologically ordered list of sales activities.</returns>
    Task<IReadOnlyList<CrmSalesActivity>> GetActivitiesByParentAsync(
        Guid? leadId,
        Guid? accountId,
        Guid? opportunityId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Gets a paged list of activities scoped by tenant, unlinked actor ownership, and D4 parent visibility predicates.
    /// </summary>
    Task<(IReadOnlyList<CrmSalesActivity> Items, int TotalCount)> GetPagedVisibleActivitiesAsync(
        int page,
        int pageSize,
        Guid tenantId,
        Guid callerUserId,
        Expression<Func<CrmLead, bool>> leadVisibility,
        Expression<Func<CrmAccountContactRef, bool>> accountVisibility,
        Expression<Func<CrmOpportunity, bool>> oppVisibility,
        SalesActivityKind? activityKind = null,
        CancellationToken ct = default
    ) => GetPagedActivitiesAsync(page, pageSize, null, null, null, activityKind, ct);

    /// <summary>
    /// Gets a paged list of D4-visible activities with allowlisted server-side sorting.
    /// </summary>
    Task<(IReadOnlyList<CrmSalesActivity> Items, int TotalCount)> GetPagedVisibleActivitiesAsync(
        int page,
        int pageSize,
        Guid tenantId,
        Guid callerUserId,
        Expression<Func<CrmLead, bool>> leadVisibility,
        Expression<Func<CrmAccountContactRef, bool>> accountVisibility,
        Expression<Func<CrmOpportunity, bool>> oppVisibility,
        SalesActivityKind? activityKind,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) =>
        GetPagedVisibleActivitiesAsync(
            page,
            pageSize,
            tenantId,
            callerUserId,
            leadVisibility,
            accountVisibility,
            oppVisibility,
            activityKind,
            ct
        );

    /// <summary>
    /// Computes SQL-pushed activity kind and cross-module link counts for visible records.
    /// Returns <see langword="null"/> only on default/unconfigured test doubles.
    /// </summary>
    Task<CrmActivitySummaryAggregate?> GetScopedActivitySummaryAggregateAsync(
        Guid tenantId,
        Guid callerUserId,
        Expression<Func<CrmLead, bool>> leadVisibility,
        Expression<Func<CrmAccountContactRef, bool>> accountVisibility,
        Expression<Func<CrmOpportunity, bool>> oppVisibility,
        CancellationToken ct = default
    ) => Task.FromResult<CrmActivitySummaryAggregate?>(null);
}
