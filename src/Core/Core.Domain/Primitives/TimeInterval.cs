namespace Core.Domain.Primitives;

/// <summary>
/// A half-open UTC interval [StartUtc, EndUtc). Two intervals that only touch at a
/// boundary (one's EndUtc equals the other's StartUtc) do not overlap.
/// </summary>
public readonly record struct TimeInterval
{
    public DateTime StartUtc { get; }
    public DateTime EndUtc { get; }

    public TimeInterval(DateTime startUtc, DateTime endUtc)
    {
        if (startUtc.Kind != DateTimeKind.Utc)
            throw new ArgumentException("StartUtc must be DateTimeKind.Utc.", nameof(startUtc));
        if (endUtc.Kind != DateTimeKind.Utc)
            throw new ArgumentException("EndUtc must be DateTimeKind.Utc.", nameof(endUtc));
        if (endUtc <= startUtc)
            throw new ArgumentException("EndUtc must be strictly after StartUtc.", nameof(endUtc));

        StartUtc = startUtc;
        EndUtc = endUtc;
    }

    public TimeSpan Duration => EndUtc - StartUtc;

    /// <summary>Half-open overlap test: Start &lt; other.End AND other.Start &lt; End.</summary>
    public bool Overlaps(TimeInterval other) => StartUtc < other.EndUtc && other.StartUtc < EndUtc;

    /// <summary>True when <paramref name="instantUtc"/> falls in [StartUtc, EndUtc).</summary>
    public bool Contains(DateTime instantUtc)
    {
        if (instantUtc.Kind != DateTimeKind.Utc)
            throw new ArgumentException("instantUtc must be DateTimeKind.Utc.", nameof(instantUtc));

        return instantUtc >= StartUtc && instantUtc < EndUtc;
    }

    /// <summary>Expands the interval by non-negative setup/cleanup buffers.</summary>
    public TimeInterval Expand(TimeSpan before, TimeSpan after)
    {
        if (before < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(
                nameof(before),
                "Setup buffer must not be negative."
            );
        if (after < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(
                nameof(after),
                "Cleanup buffer must not be negative."
            );

        return new TimeInterval(StartUtc - before, EndUtc + after);
    }

    public override string ToString() => $"[{StartUtc:O}, {EndUtc:O})";
}
