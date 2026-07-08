using Core.Domain.Events;

namespace Communication.Domain.Events;

public sealed record MessageSentEvent(Guid MessageLogId, Guid TenantId, string Recipient) : DomainEvent;

public sealed record MessageDeliveryFailedEvent(Guid MessageLogId, Guid TenantId, string Recipient, string Reason) : DomainEvent;

public sealed record TemplatePublishedEvent(Guid TemplateId, Guid TenantId, int VersionNumber) : DomainEvent;
