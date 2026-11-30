using Core.Domain.Abstractions;

namespace Academy.Domain.Entities;

/// <summary>Append-only committed correction with the exact mark before and after the change.</summary>
public sealed class AttendanceCorrection : ITenantAwareEntity
{
    public Guid Id { get; init; }
    public Guid? TenantId { get; set; }
    public Guid SessionId { get; init; }
    public Guid AthleteId { get; init; }
    public Guid ActorId { get; init; }
    public DateTime ChangedAtUtc { get; init; }

    [AuditRedacted]
    public string Reason { get; init; } = string.Empty;

    [AuditRedacted]
    public string BeforeJson { get; init; } = string.Empty;

    [AuditRedacted]
    public string AfterJson { get; init; } = string.Empty;
}
