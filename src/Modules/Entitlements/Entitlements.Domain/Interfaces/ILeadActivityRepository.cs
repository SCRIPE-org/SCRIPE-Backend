
using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Repository for <see cref="LeadActivity"/> — append-only CRM audit events.
/// </summary>
public interface ILeadActivityRepository
{
    /// <summary>Append a new activity event. Never updates existing rows.</summary>
    Task AddAsync(LeadActivity activity, CancellationToken ct = default);

    /// <summary>
    /// Get the ordered activity timeline for a lead (oldest-first).
    /// </summary>
    Task<IReadOnlyList<LeadActivity>> GetByLeadIdAsync(Guid leadId, CancellationToken ct = default);
}
