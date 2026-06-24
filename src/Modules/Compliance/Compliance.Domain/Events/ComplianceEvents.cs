namespace Compliance.Domain.Events;

// All compliance domain events implement IDomainEvent (from Core.Domain via GlobalUsings).
// They are raised via entity.AddDomainEvent() and dispatched by DomainEventDispatcher after SaveChangesAsync.

/// <summary>
/// Defines the Dsr Submitted Event type in the Compliance module.
/// </summary>
public record DsrSubmittedEvent(Guid DsrId, Guid TenantId, Guid SubjectId, string RequestType) : DomainEvent;
/// <summary>
/// Defines the Dsr Approved Event type in the Compliance module.
/// </summary>
public record DsrApprovedEvent(Guid DsrId, Guid TenantId, Guid SubjectId, string RequestType, Guid ApprovedByAdminId) : DomainEvent;
/// <summary>
/// Defines the Dsr Completed Event type in the Compliance module.
/// </summary>
public record DsrCompletedEvent(Guid DsrId, Guid TenantId, Guid SubjectId, string RequestType, bool FullyCompleted) : DomainEvent;
/// <summary>
/// Defines the Dsr Rejected Event type in the Compliance module.
/// </summary>
public record DsrRejectedEvent(Guid DsrId, Guid TenantId, Guid SubjectId, string Resolution) : DomainEvent;
/// <summary>
/// Defines the Dsr Escalation Event type in the Compliance module.
/// </summary>
public record DsrEscalationEvent(Guid DsrId, Guid TenantId, DateTime Deadline, int PercentElapsed) : DomainEvent;
/// <summary>
/// Defines the Consent Granted Event type in the Compliance module.
/// </summary>
public record ConsentGrantedEvent(Guid TenantId, Guid SubjectId, string PurposeKey, string ConsentVersion) : DomainEvent;
/// <summary>
/// Defines the Consent Withdrawn Event type in the Compliance module.
/// </summary>
public record ConsentWithdrawnEvent(Guid TenantId, Guid SubjectId, string PurposeKey) : DomainEvent;
/// <summary>
/// Defines the Retention Executed Event type in the Compliance module.
/// </summary>
public record RetentionExecutedEvent(Guid PolicyId, Guid TenantId, int RecordsProcessed, bool IsSuccessful) : DomainEvent;
