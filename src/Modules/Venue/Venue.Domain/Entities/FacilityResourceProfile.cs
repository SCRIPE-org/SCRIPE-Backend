using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Venue.Domain.Entities;

/// <summary>
/// The descriptive and operational profile of a resource within a <see cref="Facility"/> —
/// what it is, its operating policy, and its usage types. FacilityOperations owns this
/// descriptive/operational truth; the schedulable identity, composition, and capacity policy
/// used for allocation belong to ResourceSchedulingBooking's <c>SchedulableResource</c>, which
/// references this profile by id only (cross-module, no FK — validated fail-closed via
/// <c>IFacilityResourceProfileReader</c>).
/// </summary>
public class FacilityResourceProfile : AuditableEntity<Guid>, ITenantAwareEntity, IHasRowVersion
{
    /// <summary>Owning tenant identifier.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>Optimistic concurrency token.</summary>
    public byte[] RowVersion { get; set; } = Guid.NewGuid().ToByteArray();

    /// <summary>Foreign key of the owning <see cref="Facility"/>.</summary>
    public Guid FacilityId { get; set; }

    /// <summary>Navigation property to the owning <see cref="Facility"/>.</summary>
    public virtual Facility Facility { get; set; } = default!;

    /// <summary>Tenant-unique code within its facility (e.g. "PITCH-1").</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Display name of the resource profile.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Optional descriptive notes for the resource profile.</summary>
    public string? Description { get; set; }

    /// <summary>Free-text resource kind (e.g. "Pitch", "Court", "Room", "Lane").</summary>
    public string ResourceKindCode { get; set; } = string.Empty;

    /// <summary>Owned default operating policy defining business hours and setup/cleanup buffers.</summary>
    public virtual OperatingPolicy? OperatingPolicy { get; set; }

    /// <summary>Declared sport or activity usage types supported by this resource profile.</summary>
    public virtual ICollection<FacilityResourceUsageType> UsageTypes { get; set; } =
        new List<FacilityResourceUsageType>();
}
