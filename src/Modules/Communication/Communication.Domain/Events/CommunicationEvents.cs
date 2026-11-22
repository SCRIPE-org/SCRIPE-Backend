using Core.Domain.Events;

namespace Communication.Domain.Events;

/// <summary>
/// Represents the MessageSentEvent type.
/// </summary>
public sealed record MessageSentEvent(Guid MessageLogId, Guid TenantId, string Recipient)
    : DomainEvent;

/// <summary>
/// Represents the MessageDeliveryFailedEvent type.
/// </summary>
public sealed record MessageDeliveryFailedEvent(
    Guid MessageLogId,
    Guid TenantId,
    string Recipient,
    string Reason
) : DomainEvent;

/// <summary>
/// Represents the TemplatePublishedEvent type.
/// </summary>
public sealed record TemplatePublishedEvent(Guid TemplateId, Guid TenantId, int VersionNumber)
    : DomainEvent;
