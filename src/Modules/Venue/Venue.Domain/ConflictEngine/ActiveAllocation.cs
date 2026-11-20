namespace Venue.Domain.ConflictEngine;

/// <summary>
/// An existing commitment against a resource, as already observed by the caller
/// (re-read inside the persistence transaction before evaluation). Represents
/// a <c>Held</c>, <c>Confirmed</c>, or <c>CheckedIn</c> allocation — the three capacity-holding
/// reservation states.
///
/// <see cref="Interval"/> is already normalized: any setup/cleanup buffer that applied when
/// this allocation was originally written is already baked in (D-10 — buffers are applied
/// during normalization, before conflict evaluation, and that evaluation already happened once
/// for this row). <see cref="ConflictEvaluator.Evaluate"/> does not re-expand it.
/// </summary>
public sealed record ActiveAllocation
{
    /// <summary>Identifier of the schedulable resource holding this allocation.</summary>
    public Guid ResourceId { get; }

    /// <summary>Committed capacity quantity consumed by this allocation.</summary>
    public int Quantity { get; }

    /// <summary>Normalized UTC half-open interval (buffers already included) covered by this allocation.</summary>
    public TimeInterval Interval { get; }

    /// <summary>
    /// Initializes a new <see cref="ActiveAllocation"/> instance.
    /// </summary>
    /// <param name="resourceId">Identifier of the allocated resource.</param>
    /// <param name="quantity">Positive capacity quantity consumed by the allocation.</param>
    /// <param name="interval">Normalized UTC half-open interval of the commitment.</param>
    public ActiveAllocation(Guid resourceId, int quantity, TimeInterval interval)
    {
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity must be positive.");

        ResourceId = resourceId;
        Quantity = quantity;
        Interval = interval;
    }
}
