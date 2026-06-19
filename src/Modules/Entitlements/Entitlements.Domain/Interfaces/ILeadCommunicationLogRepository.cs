using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Repository for <see cref="LeadCommunicationLog"/> — append-only email audit records for leads.
/// </summary>
public interface ILeadCommunicationLogRepository
{
    /// <summary>Persist a new communication log entry. Caller must SaveChangesAsync.</summary>
    Task AddAsync(LeadCommunicationLog log, CancellationToken ct = default);

    /// <summary>Returns all communication logs for a lead, newest first.</summary>
    Task<IReadOnlyList<LeadCommunicationLog>> GetByLeadIdAsync(
        Guid leadId,
        CancellationToken ct = default);
}
