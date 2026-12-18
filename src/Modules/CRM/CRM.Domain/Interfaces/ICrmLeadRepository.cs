using System.Linq.Expressions;
using Core.Domain.Abstractions;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Domain.Interfaces;

/// <summary>
/// Repository interface for CRM Lead aggregate roots.
/// Manages lead lifecycle, qualification, duplicate checks, and D4/B visibility.
/// </summary>
public interface ICrmLeadRepository : IRepository<CrmLead, Guid>
{
    /// <summary>
    /// Gets a paged list of CRM leads filtered by D4 visibility predicate, search query, and status.
    /// </summary>
    /// <param name="page">Page index (1-based).</param>
    /// <param name="pageSize">Number of items per page.</param>
    /// <param name="visibilityFilter">Optional D4/B row-level security predicate.</param>
    /// <param name="search">Optional text search across contact and company names.</param>
    /// <param name="status">Optional lead status filter.</param>
    /// <param name="includeEmailInSearch">Whether to include email field in text search.</param>
    /// <param name="includePhoneInSearch">Whether to include phone field in text search.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Paged tuple containing matched leads and total count.</returns>
    Task<(IReadOnlyList<CrmLead> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Expression<Func<CrmLead, bool>>? visibilityFilter = null,
        string? search = null,
        LeadStatus? status = null,
        bool includeEmailInSearch = true,
        bool includePhoneInSearch = true,
        CancellationToken ct = default
    );

    /// <summary>
    /// Gets a paged list of CRM leads filtered by D4 visibility predicate, search query, status, and allowlisted sorting.
    /// </summary>
    Task<(IReadOnlyList<CrmLead> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Expression<Func<CrmLead, bool>>? visibilityFilter,
        string? search,
        LeadStatus? status,
        bool includeEmailInSearch,
        bool includePhoneInSearch,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) =>
        GetPagedAsync(
            page,
            pageSize,
            visibilityFilter,
            search,
            status,
            includeEmailInSearch,
            includePhoneInSearch,
            ct
        );

    /// <summary>
    /// Retrieves a lead by ID with tracking for state modifications.
    /// </summary>
    /// <param name="id">Lead identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Tracked lead aggregate root or null if not found.</returns>
    Task<CrmLead?> GetByIdWithTrackingAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Checks if a lead with the specified email already exists for the tenant.
    /// </summary>
    /// <param name="email">Email address to check.</param>
    /// <param name="excludeId">Optional lead ID to exclude from deduplication check.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>True if duplicate email exists for tenant; otherwise false.</returns>
    Task<bool> ExistsByEmailAsync(
        string email,
        Guid? excludeId = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Finds any active lead matching company name or email address.
    /// </summary>
    Task<CrmLead?> FindActiveLeadByCompanyOrEmailAsync(
        string company,
        string email,
        CancellationToken ct = default
    );

    /// <summary>
    /// Counts leads created today (UTC).
    /// </summary>
    Task<int> CountTodayAsync(CancellationToken ct = default);

    /// <summary>
    /// Computes SQL-pushed lead status counts for the supplied D4 visibility predicate.
    /// Returns <see langword="null"/> only on default/unconfigured test doubles.
    /// </summary>
    Task<CrmLeadFunnelAggregate?> GetScopedFunnelAggregateAsync(
        Expression<Func<CrmLead, bool>> visibilityFilter,
        CancellationToken ct = default
    ) => Task.FromResult<CrmLeadFunnelAggregate?>(null);

    /// <summary>
    /// Batch-loads non-deleted CRM leads by identifier with AsNoTracking and Oracle-safe IN chunking.
    /// Returns <see langword="null"/> only on default/unconfigured test doubles.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, CrmLead>?> GetByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken ct = default
    ) => Task.FromResult<IReadOnlyDictionary<Guid, CrmLead>?>(null);

    /// <summary>
    /// Counts committed non-deleted leads that currently consume <c>CRM.MaxLeads</c> quota
    /// (<c>Status != LeadStatus.Converted</c>). Returns <see langword="null"/> on legacy test doubles.
    /// </summary>
    Task<int?> CountActiveNonConvertedForTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    ) => Task.FromResult<int?>(null);

    /// <summary>
    /// Checks whether durable settlement for <paramref name="eventId"/> has already been recorded.
    /// </summary>
    Task<bool> HasQuotaSettlementCompletedAsync(
        Guid eventId,
        string handlerName,
        CancellationToken ct = default
    ) => Task.FromResult(false);

    /// <summary>
    /// Marks the Outbox/Inbox settlement record for <paramref name="eventId"/> completed once quota sync succeeds.
    /// </summary>
    Task MarkQuotaSettlementCompletedAsync(
        Guid eventId,
        string handlerName,
        CancellationToken ct = default
    ) => Task.CompletedTask;
}
