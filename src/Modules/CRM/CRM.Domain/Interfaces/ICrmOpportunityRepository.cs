using System.Linq.Expressions;
using Core.Domain.Abstractions;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Domain.Interfaces;

/// <summary>
/// Repository interface for CRM Opportunity aggregate roots.
/// Handles paginated discovery, stage history audit trail, and D4/B row-level security predicates.
/// </summary>
public interface ICrmOpportunityRepository : IRepository<CrmOpportunity, Guid>
{
    /// <summary>
    /// Gets a paged list of opportunities filtered by visibility predicate, search string, status, stage, and currency.
    /// </summary>
    /// <param name="page">Page index (1-based).</param>
    /// <param name="pageSize">Number of items per page.</param>
    /// <param name="visibilityFilter">Optional D4/B row-level security predicate.</param>
    /// <param name="search">Optional text search across title.</param>
    /// <param name="status">Optional status filter (Open, Won, Lost).</param>
    /// <param name="stageKey">Optional active stage key filter.</param>
    /// <param name="currencyCode">Optional ISO currency filter.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Paged tuple containing matched opportunities and total count.</returns>
    Task<(IReadOnlyList<CrmOpportunity> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Expression<Func<CrmOpportunity, bool>>? visibilityFilter = null,
        string? search = null,
        OpportunityStatus? status = null,
        string? stageKey = null,
        string? currencyCode = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Gets a paged list of opportunities with allowlisted server-side sorting.
    /// </summary>
    Task<(IReadOnlyList<CrmOpportunity> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Expression<Func<CrmOpportunity, bool>>? visibilityFilter,
        string? search,
        OpportunityStatus? status,
        string? stageKey,
        string? currencyCode,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) =>
        GetPagedAsync(page, pageSize, visibilityFilter, search, status, stageKey, currencyCode, ct);

    /// <summary>
    /// Retrieves a single opportunity by ID with EF change tracking enabled for mutations.
    /// </summary>
    /// <param name="id">Unique identifier of the opportunity.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Opportunity aggregate root or null if not found.</returns>
    Task<CrmOpportunity?> GetByIdWithTrackingAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Retrieves the append-only stage history audit trail for an opportunity.
    /// </summary>
    /// <param name="opportunityId">Identifier of the target opportunity.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Read-only collection of stage history entries ordered chronologically.</returns>
    Task<IReadOnlyList<CrmOpportunityStageHistory>> GetStageHistoryAsync(
        Guid opportunityId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Adds a new append-only stage history record to the persistence context.
    /// </summary>
    /// <param name="history">Stage history record to persist.</param>
    void AddStageHistory(CrmOpportunityStageHistory history);

    /// <summary>
    /// Retrieves open opportunities currently lacking a verified CanonicalContactId link.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>List of open unverified opportunities.</returns>
    Task<IReadOnlyList<CrmOpportunity>> GetOpenWithoutContactAsync(CancellationToken ct = default);

    /// <summary>
    /// Retrieves Buying Committee stakeholder contact roles for the specified opportunity (`SCRIPE-765`).
    /// </summary>
    Task<IReadOnlyList<CrmDealContactRole>> GetContactRolesAsync(
        Guid opportunityId,
        CancellationToken ct = default
    ) => Task.FromResult<IReadOnlyList<CrmDealContactRole>>(Array.Empty<CrmDealContactRole>());

    /// <summary>
    /// Adds a Buying Committee stakeholder contact role (`SCRIPE-765`).
    /// </summary>
    Task<CrmDealContactRole> AddContactRoleAsync(
        CrmDealContactRole role,
        CancellationToken ct = default
    ) => Task.FromResult(role);

    /// <summary>
    /// Removes a Buying Committee stakeholder contact role (`SCRIPE-765`).
    /// </summary>
    Task<bool> RemoveContactRoleAsync(
        Guid opportunityId,
        Guid roleId,
        CancellationToken ct = default
    ) => Task.FromResult(true);

    /// <summary>
    /// Batch-retrieves Buying Committee stakeholder contact roles for a page of opportunities.
    /// </summary>
    Task<IReadOnlyList<CrmDealContactRole>> GetContactRolesByOpportunityIdsAsync(
        IReadOnlyCollection<Guid> opportunityIds,
        CancellationToken ct = default
    ) => Task.FromResult<IReadOnlyList<CrmDealContactRole>>(Array.Empty<CrmDealContactRole>());

    /// <summary>
    /// Finds a Buying Committee role for a given tenant, opportunity, and contact contact including soft-deleted rows,
    /// allowing safe reactivation instead of tripping unique index constraint violations.
    /// </summary>
    Task<CrmDealContactRole?> FindContactRoleIncludingDeletedAsync(
        Guid tenantId,
        Guid opportunityId,
        Guid canonicalContactId,
        CancellationToken ct = default
    ) => Task.FromResult<CrmDealContactRole?>(null);

    /// <summary>
    /// Clears <c>IsPrimary</c> from other buying committee members when designating a primary stakeholder.
    /// </summary>
    Task ClearPrimaryContactFlagAsync(
        Guid opportunityId,
        Guid excludeRoleId,
        CancellationToken ct = default
    ) => Task.CompletedTask;

    /// <summary>
    /// Batch-counts opportunities grouped by commercial account ID under an optional visibility predicate.
    /// </summary>
    async Task<IReadOnlyDictionary<Guid, int>> CountByAccountIdsAsync(
        IReadOnlyCollection<Guid> accountIds,
        Expression<Func<CrmOpportunity, bool>>? visibilityFilter = null,
        CancellationToken ct = default
    )
    {
        var counts = new Dictionary<Guid, int>();
        foreach (var accountId in accountIds.Where(id => id != Guid.Empty).Distinct())
        {
            Expression<Func<CrmOpportunity, bool>> pred = o => o.AccountId == accountId;
            if (visibilityFilter != null)
            {
                var param = visibilityFilter.Parameters[0];
                var eq = Expression.Equal(
                    Expression.Property(param, nameof(CrmOpportunity.AccountId)),
                    Expression.Constant((Guid?)accountId, typeof(Guid?))
                );
                pred = Expression.Lambda<Func<CrmOpportunity, bool>>(
                    Expression.AndAlso(eq, visibilityFilter.Body),
                    param
                );
            }

            var (_, total) = await GetPagedAsync(1, 1, pred, ct: ct);
            counts[accountId] = total;
        }

        return counts;
    }

    /// <summary>
    /// Computes SQL-pushed currency/stage totals and closed deal velocity for visible opportunities.
    /// Returns <see langword="null"/> only on default/unconfigured test doubles.
    /// </summary>
    Task<CrmOpportunityReportAggregate?> GetScopedReportAggregateAsync(
        Expression<Func<CrmOpportunity, bool>> visibilityFilter,
        CancellationToken ct = default
    ) => Task.FromResult<CrmOpportunityReportAggregate?>(null);

    /// <summary>
    /// Batch-loads non-deleted CRM opportunities by identifier with AsNoTracking and Oracle-safe IN chunking.
    /// Returns <see langword="null"/> only on default/unconfigured test doubles.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, CrmOpportunity>?> GetByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken ct = default
    ) => Task.FromResult<IReadOnlyDictionary<Guid, CrmOpportunity>?>(null);
}
