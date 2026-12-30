using System.Linq.Expressions;
using Core.Domain.Abstractions;
using CRM.Domain.Entities;

namespace CRM.Domain.Interfaces;

/// <summary>
/// Repository interface for CRM Contact Contact Reference projections.
/// Manages stakeholder and individual contacts mapped to Contacts Person entities under D4/B visibility.
/// </summary>
public interface ICrmPersonContactRefRepository : IRepository<CrmPersonContactRef, Guid>
{
    /// <summary>
    /// Retrieves a commercial contact projection by its underlying canonical PersonContactId.
    /// </summary>
    /// <param name="personContactId">Contacts person contact identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Contact reference projection or null if unmapped.</returns>
    Task<CrmPersonContactRef?> GetByPersonContactIdAsync(
        Guid personContactId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Retrieves a contact projection by its CRM identifier with change tracking enabled.
    /// </summary>
    /// <param name="id">CRM contact identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Tracked contact reference entity or null if not found.</returns>
    Task<CrmPersonContactRef?> GetByIdWithTrackingAsync(Guid id, CancellationToken ct = default);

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
    Task<(IReadOnlyList<CrmPersonContactRef> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Expression<Func<CrmPersonContactRef, bool>>? visibilityFilter = null,
        string? search = null,
        Guid? primaryAccountId = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Gets a paged list of contacts with allowlisted server-side sorting.
    /// </summary>
    Task<(IReadOnlyList<CrmPersonContactRef> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Expression<Func<CrmPersonContactRef, bool>>? visibilityFilter,
        string? search,
        Guid? primaryAccountId,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) => GetPagedAsync(page, pageSize, visibilityFilter, search, primaryAccountId, ct);

    /// <summary>
    /// Gets a paged list of contacts matching resolved canonical Contacts Person IDs or CRM attributes.
    /// </summary>
    Task<(IReadOnlyList<CrmPersonContactRef> Items, int TotalCount)> GetPagedMatchingContactIdsAsync(
        int page,
        int pageSize,
        Expression<Func<CrmPersonContactRef, bool>>? visibilityFilter,
        string? search,
        Guid? primaryAccountId,
        IReadOnlyCollection<Guid>? matchedPersonContactIds,
        CancellationToken ct = default
    ) => GetPagedAsync(page, pageSize, visibilityFilter, search, primaryAccountId, ct);

    /// <summary>
    /// Gets a paged list of contacts matching Contacts IDs with allowlisted server-side sorting.
    /// </summary>
    Task<(IReadOnlyList<CrmPersonContactRef> Items, int TotalCount)> GetPagedMatchingContactIdsAsync(
        int page,
        int pageSize,
        Expression<Func<CrmPersonContactRef, bool>>? visibilityFilter,
        string? search,
        Guid? primaryAccountId,
        IReadOnlyCollection<Guid>? matchedPersonContactIds,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) =>
        GetPagedMatchingContactIdsAsync(
            page,
            pageSize,
            visibilityFilter,
            search,
            primaryAccountId,
            matchedPersonContactIds,
            ct
        );

    Task<IReadOnlyDictionary<Guid, CrmPersonContactRef>> GetByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken ct = default
    ) =>
        Task.FromResult<IReadOnlyDictionary<Guid, CrmPersonContactRef>>(
            new Dictionary<Guid, CrmPersonContactRef>()
        );

    /// <summary>
    /// Batch-retrieves commercial contact projections keyed by canonical <c>PersonContactId</c>.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, CrmPersonContactRef>> GetByPersonContactIdsAsync(
        IReadOnlyCollection<Guid> personContactIds,
        CancellationToken ct = default
    ) =>
        Task.FromResult<IReadOnlyDictionary<Guid, CrmPersonContactRef>>(
            new Dictionary<Guid, CrmPersonContactRef>()
        );

    /// <summary>
    /// Batch-counts contacts grouped by <c>PrimaryAccountId</c> under an optional visibility predicate.
    /// </summary>
    async Task<IReadOnlyDictionary<Guid, int>> CountByAccountIdsAsync(
        IReadOnlyCollection<Guid> accountIds,
        Expression<Func<CrmPersonContactRef, bool>>? visibilityFilter = null,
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
