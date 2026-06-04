namespace Compliance.Domain.Events;

// All compliance domain events implement IDomainEvent (from Core.Domain via GlobalUsings).
// They are raised via entity.AddDomainEvent() and dispatched by DomainEventDispatcher after SaveChangesAsync.

public record DsrSubmittedEvent(Guid DsrId, Guid TenantId, Guid SubjectId, string RequestType) : DomainEvent;
public record DsrApprovedEvent(Guid DsrId, Guid TenantId, Guid SubjectId, string RequestType, Guid ApprovedByAdminId) : DomainEvent;
public record DsrCompletedEvent(Guid DsrId, Guid TenantId, Guid SubjectId, string RequestType, bool FullyCompleted) : DomainEvent;
public record DsrRejectedEvent(Guid DsrId, Guid TenantId, Guid SubjectId, string Resolution) : DomainEvent;
public record DsrEscalationEvent(Guid DsrId, Guid TenantId, DateTime Deadline, int PercentElapsed) : DomainEvent;
public record ConsentGrantedEvent(Guid TenantId, Guid SubjectId, string PurposeKey, string ConsentVersion) : DomainEvent;
public record ConsentWithdrawnEvent(Guid TenantId, Guid SubjectId, string PurposeKey) : DomainEvent;
public record RetentionExecutedEvent(Guid PolicyId, Guid TenantId, int RecordsProcessed, bool IsSuccessful) : DomainEvent;
