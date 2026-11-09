using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Venue.Domain.Entities;

/// <summary>
/// The schedulable identity of a bookable resource. ResourceSchedulingBooking owns this
/// identity, its composition (parent/child, for e.g. a "Court Complex" composed of individual
/// courts), its named units, and its capacity policy — never the descriptive/operational truth,
/// which belongs to FacilityOperations' <see cref="FacilityResourceProfileId"/> (cross-module id,
/// no FK — validated fail-closed via <c>IFacilityResourceProfileReader</c>).
/// </summary>
public class SchedulableResource : AuditableEntity<Guid>, ITenantAwareEntity, IHasRowVersion
{
    public Guid? TenantId { get; set; }

    /// <summary>Optimistic concurrency token.</summary>
    public byte[] RowVersion { get; set; } = Guid.NewGuid().ToByteArray();

    /// <summary>The FacilityOperations resource profile this schedules against (cross-module id, no FK).</summary>
    public Guid FacilityResourceProfileId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    /// <summary>Same-module self-reference for composition (e.g. "Court 1" under "Court Complex").</summary>
    public Guid? ParentSchedulableResourceId { get; set; }

    public virtual SchedulableResource? ParentNavigation { get; set; }

    public virtual ICollection<SchedulableResource> Children { get; set; } =
        new List<SchedulableResource>();

    /// <summary>
    /// True when this resource is a composite parent whose own capacity is not independently
    /// bookable (its capacity is the aggregate of its children — a Slice B conflict-engine
    /// concern). A composite resource has no <see cref="Capacity"/> of its own.
    /// </summary>
    public bool IsComposite { get; set; }

    /// <summary>Label for interchangeable named units this leaf resource represents (e.g. "Court", "Lane").</summary>
    public string? NamedUnitLabel { get; set; }

    /// <summary>Number of interchangeable named units (e.g. 4 identical courts under one schedulable identity).</summary>
    public int UnitCount { get; set; } = 1;

    public virtual CapacityPolicy? Capacity { get; set; }

    /// <summary>
    /// Optional booking slot policy defining the authoritative slot duration and start grid for this resource.
    /// When null, legacy unconstrained intervals apply.
    /// </summary>
    public virtual BookingSlotPolicy? SlotPolicy { get; set; }

    public PublicationStatus PublicationStatus { get; set; } = PublicationStatus.Draft;

    public DateTime? PublishedAtUtc { get; set; }

    public DateTime? ArchivedAtUtc { get; set; }
    public string? ImageUrl { get; set; }
    public string? PhotoMetadata { get; set; }
}
