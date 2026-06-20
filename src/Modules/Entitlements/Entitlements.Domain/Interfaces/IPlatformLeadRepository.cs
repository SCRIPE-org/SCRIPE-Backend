using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Repository for <see cref="PlatformLead"/> — CRM lead records from the contact-sales form.
/// </summary>
public interface IPlatformLeadRepository
{
    /// <summary>
    /// Persist a new lead.  Called inside a transaction; caller must SaveChangesAsync.
    /// </summary>
    Task AddAsync(PlatformLead lead, CancellationToken ct = default);

    /// <summary>Get a lead by its primary key.</summary>
    Task<PlatformLead?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Deduplicate check: return the most-recent lead with the same email &amp; company
    /// submitted within <paramref name="withinHours"/> hours (default 168 h = 7 days).
    /// Returns null when no duplicate exists.
    /// </summary>
    Task<PlatformLead?> FindDuplicateAsync(
        string email,
        string companyName,
        int withinHours = 168,
        CancellationToken ct = default);

    /// <summary>
    /// Daily cap check: count leads submitted since UTC midnight today.
    /// </summary>
    Task<int> CountTodayAsync(CancellationToken ct = default);

    /// <summary>Paginated list for the admin panel.</summary>
    Task<(IReadOnlyList<PlatformLead> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        LeadStatus? statusFilter,
        string? search,
        CancellationToken ct = default);

    /// <summary>Persist status/note/assignment changes.</summary>
    Task UpdateAsync(PlatformLead lead, CancellationToken ct = default);

    /// <summary>
    /// Find an active lead by exact company name. An active lead is one that is not Closed or Converted.
    /// </summary>
    Task<PlatformLead?> FindActiveLeadByCompanyAsync(string companyName, CancellationToken ct = default);
}

