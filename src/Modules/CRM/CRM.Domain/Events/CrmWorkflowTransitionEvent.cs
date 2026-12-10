using Core.Domain.Events;

namespace CRM.Domain.Events;

/// <summary>
/// Outbox-persisted domain event emitted when a CRM workflow transition fires
/// <c>action.emit_event_webhook</c> inside the committed database transaction.
/// </summary>
public sealed record CrmWorkflowTransitionEvent(
    Guid TenantId,
    string EntityType,
    Guid EntityId,
    string PipelineKey,
    string FromStageKey,
    string ToStageKey,
    string DomainEventKey,
    Guid ActorUserId,
    DateTime OccurredAtUtc
) : DomainEvent;
