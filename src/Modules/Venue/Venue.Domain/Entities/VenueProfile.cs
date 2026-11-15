using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Venue.Domain.Entities;

/// <summary>
/// The venue-level operational profile for an <c>OrganizationCore.Site</c> (referenced by
/// <see cref="SiteId"/>, validated via <c>ISiteReader</c> — no cross-module FK). Root of the
/// FacilityOperations aggregate chain: a venue owns one or more <see cref="Facility"/>.
/// </summary>
public class VenueProfile : AuditableEntity<Guid>, ITenantAwareEntity, IHasRowVersion
{
    /// <summary>Owning tenant identifier.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>Optimistic concurrency token.</summary>
    public byte[] RowVersion { get; set; } = Guid.NewGuid().ToByteArray();

    /// <summary>The OrganizationCore Site this venue operates at (cross-module id, no FK).</summary>
    public Guid SiteId { get; set; }

    /// <summary>Short tenant-unique venue code (e.g. "MAIN", "NORTH-CAMPUS").</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Display name of the venue profile.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Optional descriptive summary of the venue profile.</summary>
    public string? Description { get; set; }

    /// <summary>Whether the unauthenticated guest booking experience channel is enabled for this venue.</summary>
    public bool EnableGuestExperience { get; set; } = false;

    /// <summary>Whether the cancellation action is exposed to guests through the guest experience channel.</summary>
    public bool ExposeCancellationToGuests { get; set; } = false;

    /// <summary>Physical facilities operating under this venue profile.</summary>
    public virtual ICollection<Facility> Facilities { get; set; } = new List<Facility>();
}
