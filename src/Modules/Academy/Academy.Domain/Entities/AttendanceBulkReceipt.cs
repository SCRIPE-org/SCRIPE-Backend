using Core.Domain.Abstractions;

namespace Academy.Domain.Entities;

/// <summary>The committed response to a single actor's bulk attendance intent.</summary>
public sealed class AttendanceBulkReceipt : ITenantAwareEntity
{
    public Guid Id { get; init; }
    public Guid? TenantId { get; set; }
    public Guid SessionId { get; init; }
    public Guid ActorId { get; init; }
    public Guid IdempotencyKey { get; init; }
    public string Fingerprint { get; init; } = string.Empty;
    [AuditRedacted]
    public string ResponseJson { get; init; } = string.Empty;
}
