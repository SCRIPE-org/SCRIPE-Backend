using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Venue.Domain.Entities;

/// <summary>
/// A physical facility inside a <see cref="VenueProfile"/> (a building, pitch cluster, or
/// standalone court block). Owns one or more <see cref="FacilityResourceProfile"/>.
/// </summary>
public class Facility : AuditableEntity<Guid>, ITenantAwareEntity, IHasRowVersion
{
    public Guid? TenantId { get; set; }

    /// <summary>Optimistic concurrency token.</summary>
    public byte[] RowVersion { get; set; } = Guid.NewGuid().ToByteArray();

    public Guid VenueProfileId { get; set; }

    public virtual VenueProfile VenueProfileNavigation { get; set; } = null!;

    /// <summary>Tenant-unique facility code within its venue (e.g. "BLD-A").</summary>
    public string Code { get; set; } = null!;

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public virtual ICollection<FacilityResourceProfile> ResourceProfiles { get; set; } = new List<FacilityResourceProfile>();
}
