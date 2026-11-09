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
    /// Retrieves open opportunities currently lacking a verified PartyId link.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>List of open unverified opportunities.</returns>
    Task<IReadOnlyList<CrmOpportunity>> GetOpenWithoutPartyAsync(CancellationToken ct = default);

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
}
