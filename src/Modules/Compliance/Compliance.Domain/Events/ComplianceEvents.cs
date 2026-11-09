namespace Compliance.Domain.Events;

// All compliance domain events implement IDomainEvent (from Core.Domain via GlobalUsings).
// They are raised via entity.AddDomainEvent() and dispatched by DomainEventDispatcher after SaveChangesAsync.

/// <summary>
/// Defines utility methods and parameters for the Dsr Submitted Event component within the identity, billing, or system layers.
/// </summary>
public record DsrSubmittedEvent(Guid DsrId, Guid TenantId, Guid SubjectId, string RequestType)
    : DomainEvent;

/// <summary>
/// Defines utility methods and parameters for the Dsr Approved Event component within the identity, billing, or system layers.
/// </summary>
public record DsrApprovedEvent(
    Guid DsrId,
    Guid TenantId,
    Guid SubjectId,
    string RequestType,
    Guid ApprovedByAdminId
) : DomainEvent;

/// <summary>
/// Defines utility methods and parameters for the Dsr Completed Event component within the identity, billing, or system layers.
/// </summary>
public record DsrCompletedEvent(
    Guid DsrId,
    Guid TenantId,
    Guid SubjectId,
    string RequestType,
    bool FullyCompleted
) : DomainEvent;

/// <summary>
/// Defines utility methods and parameters for the Dsr Rejected Event component within the identity, billing, or system layers.
/// </summary>
public record DsrRejectedEvent(Guid DsrId, Guid TenantId, Guid SubjectId, string Resolution)
    : DomainEvent;

/// <summary>
/// Defines utility methods and parameters for the Dsr Escalation Event component within the identity, billing, or system layers.
/// </summary>
public record DsrEscalationEvent(Guid DsrId, Guid TenantId, DateTime Deadline, int PercentElapsed)
    : DomainEvent;

/// <summary>
/// Defines utility methods and parameters for the Consent Granted Event component within the identity, billing, or system layers.
/// </summary>
public record ConsentGrantedEvent(
    Guid TenantId,
    Guid SubjectId,
    string PurposeKey,
    string ConsentVersion
) : DomainEvent;

/// <summary>
/// Defines utility methods and parameters for the Consent Withdrawn Event component within the identity, billing, or system layers.
/// </summary>
public record ConsentWithdrawnEvent(Guid TenantId, Guid SubjectId, string PurposeKey) : DomainEvent;

/// <summary>
/// Defines utility methods and parameters for the Retention Executed Event component within the identity, billing, or system layers.
/// </summary>
public record RetentionExecutedEvent(
    Guid PolicyId,
    Guid TenantId,
    int RecordsProcessed,
    bool IsSuccessful
) : DomainEvent;
