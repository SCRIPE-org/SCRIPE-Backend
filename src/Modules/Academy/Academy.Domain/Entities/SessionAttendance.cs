using Academy.Domain.Enums;
using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Academy.Domain.Entities;

/// <summary>The effective attendance result for one Academy athlete in a training session.</summary>
public sealed class SessionAttendance : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }
    public Guid SessionId { get; init; }
    public Guid AthleteId { get; init; }
    public AttendanceStatus Status { get; private set; }

    [AuditRedacted]
    public string? Reason { get; private set; }
    public Guid RecordedBy { get; private set; }
    public DateTime RecordedAtUtc { get; private set; }
    public Guid RowVersion { get; private set; }

    public void Record(AttendanceStatus status, string? reason, Guid actor, DateTime now)
    {
        Status = status;
        Reason = reason;
        RecordedBy = actor;
        RecordedAtUtc = now;
        RowVersion = Guid.NewGuid();
    }
}
