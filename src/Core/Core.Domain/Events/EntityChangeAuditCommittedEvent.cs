using Core.Domain.Entities;

namespace Core.Domain.Events;

/// <summary>
/// Carries a committed entity-change audit record through the owning module's transactional outbox.
/// The event ID is also the deterministic central audit-log ID, making redelivery idempotent.
/// </summary>
/// <param name="EventId">Stable ID reused as the central audit-log primary key.</param>
/// <param name="OccurredOn">UTC timestamp at which the entity change was captured.</param>
/// <param name="AuditLog">Redacted entity-change snapshot and original actor context.</param>
public sealed record EntityChangeAuditCommittedEvent(
    Guid EventId,
    DateTime OccurredOn,
    AuditLog AuditLog
) : IDomainEvent;
