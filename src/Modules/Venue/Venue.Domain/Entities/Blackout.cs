using Core.Domain.Abstractions;

namespace Venue.Domain.Entities;

/// <summary>
/// A blocking interval for a resource — the third layer of Architecture Map §7's precedence
/// chain. Blocks regardless of any <see cref="AvailabilityException"/> that says otherwise. When
/// <see cref="HardBlock"/> is true the block is a hard safety closure that cannot be overridden by
/// an opening exception without an explicit privileged override (see
/// <c>AvailabilityPrecedenceResolver</c>); when false it is a soft/operational block that an
/// exception or operator judgment may still work around.
/// </summary>
public class Blackout : AuditableEntity<Guid>, ITenantAwareEntity
{
    /// <summary>Owning tenant identifier.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>Same-module reference to the blocked schedulable resource.</summary>
    public Guid ResourceId { get; set; }

    /// <summary>Half-open UTC interval [StartUtc, EndUtc) that is blocked.</summary>
    public DateTime StartUtc { get; set; }

    /// <summary>Exclusive UTC end timestamp of the blackout interval.</summary>
    public DateTime EndUtc { get; set; }

    /// <summary>IANA timezone id the operator authored this blackout in — kept for explainability.</summary>
    public string TimeZoneId { get; set; } = string.Empty;

    /// <summary>True when this is a hard safety closure that requires a privileged override to bypass.</summary>
    public bool HardBlock { get; set; }

    /// <summary>Provider-neutral optimistic concurrency token for operator amendments.</summary>
    public long Version { get; set; } = 1;

    /// <summary>Operator-facing reason — surfaced by the conflict engine as a machine-readable-adjacent explanation (Architecture Map §6.5).</summary>
    public string Reason { get; set; } = string.Empty;

    /// <summary>Optimistic concurrency row version token.</summary>
    [Timestamp]
    public byte[] RowVersion { get; set; } = [];
}
