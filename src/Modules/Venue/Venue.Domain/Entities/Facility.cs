using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Venue.Domain.Entities;

/// <summary>
/// A physical facility inside a <see cref="VenueProfile"/> (a building, pitch cluster, or
/// standalone court block). Owns one or more <see cref="FacilityResourceProfile"/>.
/// </summary>
public class Facility : AuditableEntity<Guid>, ITenantAwareEntity, IHasRowVersion
{
    /// <summary>Owning tenant identifier.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>Optimistic concurrency token.</summary>
    public byte[] RowVersion { get; set; } = Guid.NewGuid().ToByteArray();

    /// <summary>Foreign key of the parent <see cref="VenueProfile"/>.</summary>
    public Guid VenueProfileId { get; set; }

    /// <summary>Navigation property to the owning <see cref="VenueProfile"/>.</summary>
    public virtual VenueProfile VenueProfile { get; set; } = default!;

    /// <summary>Tenant-unique facility code within its venue (e.g. "BLD-A").</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Display name of the physical facility.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Optional operator-facing description of the facility.</summary>
    public string? Description { get; set; }

    /// <summary>Resource profiles housed within this facility.</summary>
    public virtual ICollection<FacilityResourceProfile> ResourceProfiles { get; set; } =
        new List<FacilityResourceProfile>();
}
