using System.Linq.Expressions;
using Core.Domain.Abstractions;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Domain.Interfaces;

/// <summary>
/// Repository interface for CRM Lead aggregate roots.
/// </summary>
public interface ICrmLeadRepository : IRepository<CrmLead, Guid>
{
    /// <summary>
    /// Gets a paged list of CRM leads filtered by D4 visibility predicate, search query, and status.
    /// </summary>
    Task<(IReadOnlyList<CrmLead> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Expression<Func<CrmLead, bool>>? visibilityFilter = null,
        string? search = null,
        LeadStatus? status = null,
        bool includeEmailInSearch = true,
        bool includePhoneInSearch = true,
        CancellationToken ct = default);

    /// <summary>
    /// Retrieves a lead by ID with tracking for state modifications.
    /// </summary>
    Task<CrmLead?> GetByIdWithTrackingAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Checks if a lead with the specified email already exists for the tenant.
    /// </summary>
    Task<bool> ExistsByEmailAsync(string email, Guid? excludeId = null, CancellationToken ct = default);
}
