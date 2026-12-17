namespace Core.Domain.Events;

/// <summary>
/// Transactional Outbox event emitted atomically whenever a CRM lead crosses the
/// <c>Converted &lt;-&gt; Counted</c> quota boundary so standing <c>CRM.MaxLeads</c> usage
/// settles durably and converges in committed transition order even across retries or races.
/// </summary>
public sealed record CrmLeadQuotaTransitionedEvent(
    Guid TenantId,
    Guid LeadId,
    bool WasCounted,
    bool IsCounted,
    byte[] RowVersionSnapshot,
    DateTime TransitionedAtUtc,
    Guid? ReservationLeaseId = null
) : DomainEvent;
