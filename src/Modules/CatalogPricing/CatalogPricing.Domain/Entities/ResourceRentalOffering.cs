using Core.Domain.Abstractions;

namespace CatalogPricing.Domain.Entities;

/// <summary>
/// Specializes an <see cref="Offering"/> (1:1) for renting a schedulable resource. Owns no pricing
/// or scheduling truth itself — <see cref="ResourceId"/> is a cross-module reference to
/// <c>ResourceSchedulingBooking.SchedulableResource</c> (bare id, no FK, no navigation, ever —
/// <c>AGENTS.md</c> §6.1). Facility/Booking own what the resource is and how it is allocated;
/// CatalogPricing only knows it as an id to price against.
/// </summary>
public class ResourceRentalOffering : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>Same-module 1:1 reference to the offering this specializes.</summary>
    public Guid OfferingId { get; set; }

    /// <summary>
    /// Current tenant-standard price book for this rental. This is a same-module relationship;
    /// older rentals may remain null until explicitly configured and are therefore unpriceable.
    /// Replacing a price points here to a new book and archives the old one, preserving every
    /// published version as immutable commercial evidence.
    /// </summary>
    public Guid? PriceBookId { get; set; }

    /// <summary>Optimistic concurrency token for operational price configuration changes.</summary>
    public long Version { get; set; } = 1;

    /// <summary>Cross-module id (<c>ResourceSchedulingBooking.SchedulableResource</c>) — indexed,
    /// never FK'd.</summary>
    public Guid ResourceId { get; set; }

    /// <summary>Minimum bookable duration in minutes. Null means no rental-specific minimum beyond
    /// whatever the resource's own capacity policy enforces.</summary>
    public int? MinDurationMinutes { get; set; }

    /// <summary>Maximum bookable duration in minutes. Null means no rental-specific maximum.</summary>
    public int? MaxDurationMinutes { get; set; }

    /// <summary>Booking granularity in minutes (e.g. 30 = bookable only in 30-minute increments).
    /// Null means no rental-specific increment constraint.</summary>
    public int? IncrementMinutes { get; set; }
}
