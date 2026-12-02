using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace CRM.Domain.Entities;

/// <summary>
/// Server-side idempotency record ensuring exactly-once execution for mutating CRM operations.
/// </summary>
public class CrmIdempotencyReceipt : AuditableEntity<Guid>, ITenantAwareEntity
{
    /// <summary>
    /// Tenant identifier for multi-tenant data isolation.
    /// </summary>
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Logical operation key distinguishing endpoint action (e.g. "crm.opportunities.create").
    /// </summary>
    public string OperationKey { get; set; } = null!;

    /// <summary>
    /// SHA-256 hash of the client-supplied Idempotency-Key header.
    /// </summary>
    public string IdempotencyKeyHash { get; set; } = null!;

    /// <summary>
    /// SHA-256 cryptographic hash of the normalized request payload.
    /// </summary>
    public string PayloadHash { get; set; } = null!;

    /// <summary>
    /// Schema payload version for breaking migration evolutions.
    /// </summary>
    public int PayloadVersion { get; set; } = 1;

    /// <summary>
    /// Identifier of the created or modified target CRM entity, if applicable.
    /// </summary>
    public Guid? TargetEntityId { get; set; }

    /// <summary>
    /// Cached HTTP status code returned on first successful execution.
    /// </summary>
    public int StatusCode { get; set; }

    /// <summary>
    /// Cached serialized JSON response payload returned on idempotency replay.
    /// </summary>
    public string ResponsePayloadJson { get; set; } = null!;

    /// <summary>
    /// Expiration UTC timestamp after which idempotency records can be pruned.
    /// </summary>
    public DateTime ExpiresAtUtc { get; set; }

    /// <summary>
    /// Counter tracking how many times this idempotency response has been replayed.
    /// </summary>
    public int ReplayCount { get; set; }

    /// <summary>
    /// UTC timestamp of the most recent idempotent replay request.
    /// </summary>
    public DateTime? LastReplayedAtUtc { get; set; }
}
