using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace FacilityOperations.Domain.Entities;

/// <summary>
/// The venue-level operational profile for an <c>OrganizationCore.Site</c> (referenced by
/// <see cref="SiteId"/>, validated via <c>ISiteReader</c> — no cross-module FK). Root of the
/// FacilityOperations aggregate chain: a venue owns one or more <see cref="Facility"/>.
/// </summary>
public class VenueProfile : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>The OrganizationCore Site this venue operates at (cross-module id, no FK).</summary>
    public Guid SiteId { get; set; }

    /// <summary>Short tenant-unique venue code (e.g. "MAIN", "NORTH-CAMPUS").</summary>
    public string Code { get; set; } = null!;

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public virtual ICollection<Facility> Facilities { get; set; } = new List<Facility>();
}
