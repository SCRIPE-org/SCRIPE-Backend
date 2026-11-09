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
}
