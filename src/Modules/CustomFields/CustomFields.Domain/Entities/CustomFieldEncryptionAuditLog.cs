using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace CustomFields.Domain.Entities;

/// <summary>
/// Tamper-evident audit log recording sensitive custom field reveal and key rotation events.
/// Provides enterprise compliance telemetry (who revealed what, when, IP, key version).
/// </summary>
public class CustomFieldEncryptionAuditLog : AuditableEntity<Guid>, ITenantAwareEntity
{
    /// <summary>Tenant boundary identifier.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>Tenant code slug.</summary>
    public string TenantCode { get; set; } = string.Empty;

    /// <summary>Identifier of the custom field definition accessed.</summary>
    public Guid FieldDefinitionId { get; set; }

    /// <summary>Identifier of the host entity record whose field was accessed.</summary>
    public Guid EntityId { get; set; }

    /// <summary>Action performed: REVEAL, ROTATE, REWRAP, EXPORT.</summary>
    public string Action { get; set; } = "REVEAL";

    /// <summary>Platform master key ID used during decryption/operation.</summary>
    public int PlatformKeyId { get; set; }

    /// <summary>Tenant key version used during decryption/operation.</summary>
    public int TenantKeyVersion { get; set; }

    /// <summary>Identifier of the user or system principal who initiated the action.</summary>
    public string ActorId { get; set; } = string.Empty;

    /// <summary>Client IP address of the caller.</summary>
    [AuditRedacted]
    public string IpAddress { get; set; } = string.Empty;

    /// <summary>Client user agent string.</summary>
    [AuditRedacted]
    public string UserAgent { get; set; } = string.Empty;

    /// <summary>UTC timestamp when the cryptographic operation occurred.</summary>
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}
