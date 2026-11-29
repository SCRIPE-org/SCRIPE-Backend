using Core.Domain.Abstractions;

namespace Venue.Domain.Entities;

/// <summary>
/// A dated override of the base <see cref="AvailabilityCalendar"/> for one resource — the second
/// layer of Architecture Map §7's precedence chain. Can open a normally-closed interval or close a
/// normally-open one, but per §7 an opening exception can never win over a hard-blocking
/// <see cref="Blackout"/> or <see cref="MaintenanceBlock"/> without an explicit privileged override
/// (see <c>AvailabilityPrecedenceResolver</c>).
/// </summary>
public class AvailabilityException : AuditableEntity<Guid>, ITenantAwareEntity
{
    /// <summary>Owning tenant identifier.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>Same-module reference to the resource this exception applies to.</summary>
    public Guid ResourceId { get; set; }

    /// <summary>Half-open UTC interval [StartUtc, EndUtc) this exception applies to.</summary>
    public DateTime StartUtc { get; set; }

    /// <summary>Exclusive UTC end timestamp of the exception interval.</summary>
    public DateTime EndUtc { get; set; }

    /// <summary>IANA timezone id the operator authored this exception in — kept for explainability independent of the calendar's current zone.</summary>
    public string TimeZoneId { get; set; } = string.Empty;

    /// <summary>Specifies whether this exception opens or closes the resource during the interval.</summary>
    public AvailabilityExceptionMode Mode { get; set; }

    /// <summary>Operator-facing reason, always required — an exception with no explanation is not auditable.</summary>
    public string Reason { get; set; } = string.Empty;

    /// <summary>Higher wins when more than one exception overlaps the same requested interval.</summary>
    public int Priority { get; set; }

    /// <summary>Origin source that created this availability exception.</summary>
    public AvailabilityExceptionSource Source { get; set; } = AvailabilityExceptionSource.Manual;

    /// <summary>Optimistic concurrency row version token.</summary>
    [Timestamp]
    public byte[] RowVersion { get; set; } = [];
}
