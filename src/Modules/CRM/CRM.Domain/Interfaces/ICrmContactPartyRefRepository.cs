using System.Linq.Expressions;
using Core.Domain.Abstractions;
using CRM.Domain.Entities;

namespace CRM.Domain.Interfaces;

/// <summary>
/// Repository interface for CRM Contact Party Reference projections.
/// Manages stakeholder and individual contacts mapped to PartyKernel Person entities under D4/B visibility.
/// </summary>
public interface ICrmContactPartyRefRepository : IRepository<CrmContactPartyRef, Guid>
{
    /// <summary>
    /// Retrieves a commercial contact projection by its underlying canonical PersonPartyId.
    /// </summary>
    /// <param name="personPartyId">PartyKernel person party identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Contact reference projection or null if unmapped.</returns>
    Task<CrmContactPartyRef?> GetByPersonPartyIdAsync(
        Guid personPartyId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Retrieves a contact projection by its CRM identifier with change tracking enabled.
    /// </summary>
    /// <param name="id">CRM contact identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Tracked contact reference entity or null if not found.</returns>
    Task<CrmContactPartyRef?> GetByIdWithTrackingAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Gets a paged list of contacts filtered by D4/B visibility predicate, search string, and parent account ID.
    /// </summary>
    /// <param name="page">Page index (1-based).</param>
    /// <param name="pageSize">Number of items per page.</param>
    /// <param name="visibilityFilter">Optional D4/B row-level security predicate.</param>
    /// <param name="search">Optional text search across contact names and emails.</param>
    /// <param name="primaryAccountId">Optional parent Commercial Account identifier filter.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Paged tuple containing matched contacts and total record count.</returns>
    Task<(IReadOnlyList<CrmContactPartyRef> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Expression<Func<CrmContactPartyRef, bool>>? visibilityFilter = null,
        string? search = null,
        Guid? primaryAccountId = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Gets a paged list of contacts with allowlisted server-side sorting.
    /// </summary>
    Task<(IReadOnlyList<CrmContactPartyRef> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Expression<Func<CrmContactPartyRef, bool>>? visibilityFilter,
        string? search,
        Guid? primaryAccountId,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) => GetPagedAsync(page, pageSize, visibilityFilter, search, primaryAccountId, ct);

    /// <summary>
    /// Gets a paged list of contacts matching resolved canonical PartyKernel Person IDs or CRM attributes.
    /// </summary>
    Task<(IReadOnlyList<CrmContactPartyRef> Items, int TotalCount)> GetPagedMatchingPartyIdsAsync(
        int page,
        int pageSize,
        Expression<Func<CrmContactPartyRef, bool>>? visibilityFilter,
        string? search,
        Guid? primaryAccountId,
        IReadOnlyCollection<Guid>? matchedPersonPartyIds,
        CancellationToken ct = default
    ) => GetPagedAsync(page, pageSize, visibilityFilter, search, primaryAccountId, ct);

    /// <summary>
    /// Gets a paged list of contacts matching PartyKernel IDs with allowlisted server-side sorting.
    /// </summary>
    Task<(IReadOnlyList<CrmContactPartyRef> Items, int TotalCount)> GetPagedMatchingPartyIdsAsync(
        int page,
        int pageSize,
        Expression<Func<CrmContactPartyRef, bool>>? visibilityFilter,
        string? search,
        Guid? primaryAccountId,
        IReadOnlyCollection<Guid>? matchedPersonPartyIds,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) =>
        GetPagedMatchingPartyIdsAsync(
            page,
            pageSize,
            visibilityFilter,
            search,
            primaryAccountId,
            matchedPersonPartyIds,
            ct
        );

    Task<IReadOnlyDictionary<Guid, CrmContactPartyRef>> GetByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken ct = default
    ) =>
        Task.FromResult<IReadOnlyDictionary<Guid, CrmContactPartyRef>>(
            new Dictionary<Guid, CrmContactPartyRef>()
        );

    /// <summary>
    /// Batch-retrieves commercial contact projections keyed by canonical <c>PersonPartyId</c>.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, CrmContactPartyRef>> GetByPersonPartyIdsAsync(
        IReadOnlyCollection<Guid> personPartyIds,
        CancellationToken ct = default
    ) =>
        Task.FromResult<IReadOnlyDictionary<Guid, CrmContactPartyRef>>(
            new Dictionary<Guid, CrmContactPartyRef>()
        );

    /// <summary>
    /// Batch-counts contacts grouped by <c>PrimaryAccountId</c> under an optional visibility predicate.
    /// </summary>
    async Task<IReadOnlyDictionary<Guid, int>> CountByAccountIdsAsync(
        IReadOnlyCollection<Guid> accountIds,
        Expression<Func<CrmContactPartyRef, bool>>? visibilityFilter = null,
        CancellationToken ct = default
    )
    {
        var counts = new Dictionary<Guid, int>();
        foreach (var accountId in accountIds.Where(id => id != Guid.Empty).Distinct())
        {
            var (_, total) = await GetPagedAsync(1, 1, visibilityFilter, null, accountId, ct);
            counts[accountId] = total;
        }

        return counts;
    }
}
