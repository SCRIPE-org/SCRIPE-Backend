namespace ResourceSchedulingBooking.Domain.ConflictEngine;

/// <summary>
/// An existing commitment against a resource, as already observed by the caller (Architecture
/// Map §6.3 step 7 — re-read inside the persistence transaction before evaluation). Represents
/// a <c>Held</c>, <c>Confirmed</c>, or <c>CheckedIn</c> allocation — the three capacity-holding
/// reservation states per Decision Register D-01.
///
/// <see cref="Interval"/> is already normalized: any setup/cleanup buffer that applied when
/// this allocation was originally written is already baked in (D-10 — buffers are applied
/// during normalization, before conflict evaluation, and that evaluation already happened once
/// for this row). <see cref="ConflictEvaluator.Evaluate"/> does not re-expand it.
/// </summary>
public sealed record ActiveAllocation
{
    public Guid ResourceId { get; }
    public int Quantity { get; }
    public TimeInterval Interval { get; }

    public ActiveAllocation(Guid resourceId, int quantity, TimeInterval interval)
    {
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity must be positive.");

        ResourceId = resourceId;
        Quantity = quantity;
        Interval = interval;
    }
}
