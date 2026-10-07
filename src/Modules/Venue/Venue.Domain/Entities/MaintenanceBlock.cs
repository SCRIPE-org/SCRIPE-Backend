using Core.Domain.Abstractions;

namespace Venue.Domain.Entities;

/// <summary>
/// A blocking interval for a resource raised for maintenance — the fourth and final layer of
/// Architecture Map §7's precedence chain, evaluated after <see cref="Blackout"/>. Structurally a
/// twin of <see cref="Blackout"/> (own entity so the two remain independently auditable and
/// independently owned by future maintenance-specific workflows), with the same
/// <see cref="HardBlock"/>-requires-privileged-override rule.
/// </summary>
public class MaintenanceBlock : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    public Guid ResourceId { get; set; }

    /// <summary>Half-open UTC interval [StartUtc, EndUtc) that is blocked for maintenance.</summary>
    public DateTime StartUtc { get; set; }

    public DateTime EndUtc { get; set; }

    /// <summary>IANA timezone id the operator authored this maintenance block in — kept for explainability.</summary>
    public string TimeZoneId { get; set; } = string.Empty;

    /// <summary>True when this is a hard safety closure that requires a privileged override to bypass.</summary>
    public bool HardBlock { get; set; }

    /// <summary>Provider-neutral optimistic concurrency token for operator amendments.</summary>
    public long Version { get; set; } = 1;

    /// <summary>Operator-facing reason — surfaced by the conflict engine as a machine-readable-adjacent explanation (Architecture Map §6.5).</summary>
    public string Reason { get; set; } = string.Empty;

    [Timestamp]
    public byte[] RowVersion { get; set; } = [];
}
