namespace Venue.Domain.Entities;

// ARCH-EXEMPT: Owned value object configured via OwnsOne (NOT AuditableEntity)
/// <summary>
/// Owned value object: the capacity policy for a leaf (non-composite) <see cref="SchedulableResource"/>.
/// A composite resource (<see cref="SchedulableResource.IsComposite"/> true) has no capacity policy
/// of its own — its bookable capacity is the aggregate of its children, which is a Slice B
/// conflict-engine concern, not modeled here.
/// </summary>
public class CapacityPolicy
{
    /// <summary>Allocation mode governing whether usage is exclusive or pooled across concurrent units.</summary>
    public ResourceAllocationMode AllocationMode { get; set; } = ResourceAllocationMode.SingleUnit;

    /// <summary>Maximum concurrent bookings this resource accepts (must be &gt;= 1).</summary>
    public int MaxConcurrentUsage { get; set; } = 1;

    /// <summary>
    /// Always false in Slice A — overbooking policy is a Slice B conflict-engine concern.
    /// Stored (not hardcoded in code) so Slice B can introduce it as a real per-tenant toggle
    /// without a schema change.
    /// </summary>
    public bool OverbookingAllowed { get; set; }
}
