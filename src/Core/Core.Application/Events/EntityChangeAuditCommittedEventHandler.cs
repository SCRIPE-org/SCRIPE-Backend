using Core.Application.Abstractions;
using Core.Domain.Events;

namespace Core.Application.Events;

/// <summary>
/// Transfers an owning-database committed audit event to the central audit store.
/// The audit service accepts the stable event ID so an outbox redelivery cannot create duplicates.
/// </summary>
public sealed class EntityChangeAuditCommittedEventHandler(IAuditService auditService)
    : IDomainEventHandler<EntityChangeAuditCommittedEvent>
{
    /// <summary>
    /// Delivers the committed audit snapshot to the central audit service.
    /// </summary>
    /// <param name="notification">Outbox event containing the audit snapshot.</param>
    /// <param name="cancellationToken">Cancellation token for delivery.</param>
    /// <returns>A task that completes when the central audit write succeeds or its duplicate is confirmed.</returns>
    public Task Handle(
        DomainEventNotification<EntityChangeAuditCommittedEvent> notification,
        CancellationToken cancellationToken
    )
    {
        return auditService.WriteCommittedEntityChangeAsync(
            notification.Event.AuditLog,
            cancellationToken
        );
    }
}
