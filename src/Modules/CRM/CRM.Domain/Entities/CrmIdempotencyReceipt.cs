using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace CRM.Domain.Entities;

/// <summary>
/// Server-side idempotency record ensuring exactly-once execution for mutating CRM operations.
/// </summary>
public class CrmIdempotencyReceipt : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    public string OperationKey { get; set; } = null!;
    public string IdempotencyKeyHash { get; set; } = null!;
    public string PayloadHash { get; set; } = null!;
    public int PayloadVersion { get; set; } = 1;

    public Guid? TargetEntityId { get; set; }
    public int StatusCode { get; set; }
    public string ResponsePayloadJson { get; set; } = null!;

    public DateTime ExpiresAtUtc { get; set; }
    public int ReplayCount { get; set; }
    public DateTime? LastReplayedAtUtc { get; set; }
}
