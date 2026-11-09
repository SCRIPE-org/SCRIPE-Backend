namespace Venue.Domain.ConflictEngine;

/// <summary>
/// A single request to allocate <see cref="Quantity"/> units of <see cref="ResourceId"/> for
/// <see cref="Interval"/>. <see cref="BufferBefore"/>/<see cref="BufferAfter"/> are the
/// setup/cleanup buffers (Decision Register D-10) that <see cref="EffectiveInterval"/> applies
/// via <see cref="TimeInterval.Expand"/> — <see cref="Interval"/> is what the customer books;
/// <see cref="EffectiveInterval"/> is what actually has to be free.
/// </summary>
public sealed record AllocationRequest
{
    public Guid ResourceId { get; }
    public int Quantity { get; }
    public TimeInterval Interval { get; }
    public TimeSpan BufferBefore { get; }
    public TimeSpan BufferAfter { get; }

    public AllocationRequest(
        Guid resourceId,
        int quantity,
        TimeInterval interval,
        TimeSpan bufferBefore = default,
        TimeSpan bufferAfter = default
    )
    {
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity must be positive.");
        if (bufferBefore < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(
                nameof(bufferBefore),
                "Setup buffer must not be negative."
            );
        if (bufferAfter < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(
                nameof(bufferAfter),
                "Cleanup buffer must not be negative."
            );

        ResourceId = resourceId;
        Quantity = quantity;
        Interval = interval;
        BufferBefore = bufferBefore;
        BufferAfter = bufferAfter;
    }

    /// <summary>
    /// The interval actually checked for conflicts: <see cref="Interval"/> expanded by the
    /// setup/cleanup buffers. Computed on demand rather than stored, so it can never drift from
    /// <see cref="Interval"/>/<see cref="BufferBefore"/>/<see cref="BufferAfter"/>.
    /// </summary>
    public TimeInterval EffectiveInterval => Interval.Expand(BufferBefore, BufferAfter);
}
