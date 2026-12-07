using System.Linq.Expressions;
using Core.Domain.Abstractions;
using CRM.Domain.Entities;

namespace CRM.Domain.Interfaces;

/// <summary>
/// Repository interface for CRM Account Party Reference projections.
/// Manages commercial account views mapped to PartyKernel Organization entities under D4/B visibility.
/// </summary>
public interface ICrmAccountPartyRefRepository : IRepository<CrmAccountPartyRef, Guid>
{
    /// <summary>
    /// Retrieves a commercial account reference by its underlying canonical PartyId.
    /// </summary>
    /// <param name="partyId">PartyKernel organization party identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Account reference projection or null if unmapped.</returns>
    Task<CrmAccountPartyRef?> GetByPartyIdAsync(Guid partyId, CancellationToken ct = default);

    /// <summary>
    /// Retrieves a commercial account projection by its CRM identifier with change tracking enabled.
    /// </summary>
    /// <param name="id">CRM account identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Tracked account reference entity or null if not found.</returns>
    Task<CrmAccountPartyRef?> GetByIdWithTrackingAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Gets a paged list of commercial accounts filtered by D4/B visibility predicate, search string, and tier code.
    /// </summary>
    /// <param name="page">Page index (1-based).</param>
    /// <param name="pageSize">Number of items per page.</param>
    /// <param name="visibilityFilter">Optional D4/B row-level security predicate.</param>
    /// <param name="search">Optional text search across party names.</param>
    /// <param name="tierCode">Optional commercial tier code filter (e.g. "Standard", "Enterprise").</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Paged tuple containing matched accounts and total record count.</returns>
    Task<(IReadOnlyList<CrmAccountPartyRef> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Expression<Func<CrmAccountPartyRef, bool>>? visibilityFilter = null,
        string? search = null,
        string? tierCode = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Gets a paged list of commercial accounts with allowlisted server-side sorting.
    /// </summary>
    Task<(IReadOnlyList<CrmAccountPartyRef> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Expression<Func<CrmAccountPartyRef, bool>>? visibilityFilter,
        string? search,
        string? tierCode,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) => GetPagedAsync(page, pageSize, visibilityFilter, search, tierCode, ct);

    /// <summary>
    /// Gets a paged list of commercial accounts matching resolved canonical PartyKernel Organization IDs or CRM attributes.
    /// </summary>
    Task<(IReadOnlyList<CrmAccountPartyRef> Items, int TotalCount)> GetPagedMatchingPartyIdsAsync(
        int page,
        int pageSize,
        Expression<Func<CrmAccountPartyRef, bool>>? visibilityFilter,
        string? search,
        string? tierCode,
        IReadOnlyCollection<Guid>? matchedPartyIds,
        CancellationToken ct = default
    ) => GetPagedAsync(page, pageSize, visibilityFilter, search, tierCode, ct);

    /// <summary>
    /// Gets a paged list of commercial accounts matching PartyKernel IDs with allowlisted server-side sorting.
    /// </summary>
    Task<(IReadOnlyList<CrmAccountPartyRef> Items, int TotalCount)> GetPagedMatchingPartyIdsAsync(
        int page,
        int pageSize,
        Expression<Func<CrmAccountPartyRef, bool>>? visibilityFilter,
        string? search,
        string? tierCode,
        IReadOnlyCollection<Guid>? matchedPartyIds,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) =>
        GetPagedMatchingPartyIdsAsync(
            page,
            pageSize,
            visibilityFilter,
            search,
            tierCode,
            matchedPartyIds,
            ct
        );

    /// <summary>
    /// Gets a paged list of commercial accounts matching PartyKernel IDs with server-side sorting and FLS search-field gates.
    /// </summary>
    Task<(IReadOnlyList<CrmAccountPartyRef> Items, int TotalCount)> GetPagedMatchingPartyIdsAsync(
        int page,
        int pageSize,
        Expression<Func<CrmAccountPartyRef, bool>>? visibilityFilter,
        string? search,
        string? tierCode,
        IReadOnlyCollection<Guid>? matchedPartyIds,
        string? sortBy,
        string? sortDirection,
        bool includeTierInSearch,
        bool includeNotesInSearch,
        bool includeCurrencyInSearch,
        CancellationToken ct = default
    ) =>
        GetPagedMatchingPartyIdsAsync(
            page,
            pageSize,
            visibilityFilter,
            search,
            tierCode,
            matchedPartyIds,
            sortBy,
            sortDirection,
            ct
        );

    Task<IReadOnlyDictionary<Guid, CrmAccountPartyRef>> GetByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken ct = default
    ) =>
        Task.FromResult<IReadOnlyDictionary<Guid, CrmAccountPartyRef>>(
            new Dictionary<Guid, CrmAccountPartyRef>()
        );
}
