namespace Venue.Domain.ConflictEngine;

/// <summary>
/// The result of <see cref="ConflictEvaluator.Evaluate"/>: either the request is allowed, or it is
/// rejected with a named failing dimension, or — persistence-layer only, never produced by
/// <see cref="ConflictEvaluator.Evaluate"/> itself — a stale-version outcome that is retry-safe
/// rather than a hard rejection (<see cref="IsRetryable"/>). Always carries the numeric limiting
/// factor (effective capacity / consumed / requested) so a caller never has to re-derive "why"
/// from a boolean (Architecture Map §6.2: "the calculation returns the limiting factor and
/// reason, never only a number").
///
/// Construction is private; use <see cref="Allowed"/>, <see cref="Rejected"/>, or
/// <see cref="RetryRequired"/> so <see cref="IsAllowed"/>/<see cref="IsRetryable"/>/
/// <see cref="ReasonCode"/> can never disagree with each other.
/// </summary>
public sealed record ConflictEvaluation
{
    /// <summary>True when the requested allocation is permitted; otherwise false.</summary>
    public bool IsAllowed { get; }

    /// <summary>True only for <see cref="RetryRequired"/> outcomes. Distinguishes "the observed
    /// state went stale under you, try again" from a genuine hard rejection — the pure conflict
    /// decision and the CAS retry outcome share this type's shape but are never confused.</summary>
    public bool IsRetryable { get; }

    /// <summary>Structured reason code when rejected or retryable; null when allowed.</summary>
    public ConflictReasonCode? ReasonCode { get; }

    /// <summary>Human-readable explanation naming the limiting factor, e.g. "shared capacity: 3
    /// already allocated, 2 requested, limit 4" — never a generic "conflict" string.</summary>
    public string Explanation { get; }

    /// <summary>Identifier of the evaluated resource.</summary>
    public Guid ResourceId { get; }

    /// <summary>The interval actually evaluated (post buffer-expansion).</summary>
    public TimeInterval EffectiveInterval { get; }

    /// <summary>Effective capacity ceiling considered during evaluation, when applicable.</summary>
    public int? EffectiveCapacity { get; }

    /// <summary>Capacity already consumed across overlapping allocations, when applicable.</summary>
    public int? ConsumedQuantity { get; }

    /// <summary>Capacity quantity requested by the evaluated allocation, when applicable.</summary>
    public int? RequestedQuantity { get; }

    private ConflictEvaluation(
        bool isAllowed,
        bool isRetryable,
        ConflictReasonCode? reasonCode,
        string explanation,
        Guid resourceId,
        TimeInterval effectiveInterval,
        int? effectiveCapacity,
        int? consumedQuantity,
        int? requestedQuantity
    )
    {
        IsAllowed = isAllowed;
        IsRetryable = isRetryable;
        ReasonCode = reasonCode;
        Explanation = explanation;
        ResourceId = resourceId;
        EffectiveInterval = effectiveInterval;
        EffectiveCapacity = effectiveCapacity;
        ConsumedQuantity = consumedQuantity;
        RequestedQuantity = requestedQuantity;
    }

    /// <summary>
    /// Creates an allowed <see cref="ConflictEvaluation"/> outcome with optional capacity metrics.
    /// </summary>
    /// <param name="resourceId">Identifier of the evaluated resource.</param>
    /// <param name="effectiveInterval">Effective UTC interval checked including buffers.</param>
    /// <param name="explanation">Human-readable explanation of available capacity.</param>
    /// <param name="effectiveCapacity">Effective capacity limit for the resource, if applicable.</param>
    /// <param name="consumedQuantity">Already-consumed quantity during the interval, if applicable.</param>
    /// <param name="requestedQuantity">Quantity requested by the allocation, if applicable.</param>
    /// <returns>An allowed <see cref="ConflictEvaluation"/> instance.</returns>
    public static ConflictEvaluation Allowed(
        Guid resourceId,
        TimeInterval effectiveInterval,
        string explanation,
        int? effectiveCapacity = null,
        int? consumedQuantity = null,
        int? requestedQuantity = null
    ) =>
        new(
            true,
            false,
            null,
            explanation,
            resourceId,
            effectiveInterval,
            effectiveCapacity,
            consumedQuantity,
            requestedQuantity
        );

    /// <summary>
    /// Creates a hard-rejected <see cref="ConflictEvaluation"/> outcome with reason and capacity metrics.
    /// </summary>
    /// <param name="resourceId">Identifier of the evaluated resource.</param>
    /// <param name="effectiveInterval">Effective UTC interval checked including buffers.</param>
    /// <param name="reasonCode">Domain conflict dimension causing the rejection.</param>
    /// <param name="explanation">Human-readable explanation naming the limiting factor.</param>
    /// <param name="effectiveCapacity">Effective capacity limit for the resource, if applicable.</param>
    /// <param name="consumedQuantity">Already-consumed quantity during the interval, if applicable.</param>
    /// <param name="requestedQuantity">Quantity requested by the allocation, if applicable.</param>
    /// <returns>A rejected <see cref="ConflictEvaluation"/> instance.</returns>
    public static ConflictEvaluation Rejected(
        Guid resourceId,
        TimeInterval effectiveInterval,
        ConflictReasonCode reasonCode,
        string explanation,
        int? effectiveCapacity = null,
        int? consumedQuantity = null,
        int? requestedQuantity = null
    ) =>
        new(
            false,
            false,
            reasonCode,
            explanation,
            resourceId,
            effectiveInterval,
            effectiveCapacity,
            consumedQuantity,
            requestedQuantity
        );

    /// <summary>
    /// Never returned by <see cref="ConflictEvaluator.Evaluate"/>. Exists so a persistence layer
    /// that just lost a <c>ResourceCapacityBucket</c> compare-and-swap (Decision Register D-24)
    /// — 0 rows affected on <c>UPDATE … WHERE Version = @observed</c>, retry budget exhausted —
    /// can report the same shape, with <see cref="IsRetryable"/> true and
    /// <paramref name="guidance"/> carrying the "safe remediation guidance" the error taxonomy
    /// requires (Release 1 §17.1) instead of inventing a second result type.
    /// </summary>
    public static ConflictEvaluation RetryRequired(
        Guid resourceId,
        TimeInterval effectiveInterval,
        string guidance
    ) =>
        new(
            false,
            true,
            ConflictReasonCode.ConcurrencyRetryRequired,
            guidance,
            resourceId,
            effectiveInterval,
            null,
            null,
            null
        );
}
