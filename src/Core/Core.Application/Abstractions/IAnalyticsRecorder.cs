using Core.Application.Common;

namespace Core.Application.Abstractions;

/// <summary>
/// Input describing a single metric event to record. Other modules build this
/// in-process and hand it to <see cref="IAnalyticsRecorder"/>; they never touch the
/// Analytics DbContext or entities directly (no cross-module coupling).
/// </summary>
public sealed record RecordAnalyticsEvent
{
    /// <summary>Stable metric-event name in "{module}.{event}" form (required).</summary>
    public required string EventName { get; init; }

    /// <summary>The emitting module's registry name (required).</summary>
    public required string SourceModule { get; init; }

    /// <summary>Payload schema version for this event name (defaults to 1).</summary>
    public int SchemaVersion { get; init; } = 1;

    /// <summary>Optional registered entity-type key of the subject (validated).</summary>
    public string? SubjectEntityTypeKey { get; init; }

    /// <summary>Optional subject entity id in its owning module.</summary>
    public Guid? SubjectEntityId { get; init; }

    /// <summary>Optional actor id that caused the event (null = system/automated).</summary>
    public Guid? ActorId { get; init; }

    /// <summary>Optional correlation id grouping events from one logical operation.</summary>
    public Guid? CorrelationId { get; init; }

    /// <summary>Optional numeric measure (amount, minutes, seats).</summary>
    public decimal? Value { get; init; }

    /// <summary>Optional unit for <see cref="Value"/>.</summary>
    public string? Unit { get; init; }

    /// <summary>Optional non-sensitive JSON dimensions. Must not carry PII/secrets.</summary>
    public string? PayloadJson { get; init; }

    /// <summary>When the measured thing happened (UTC). Defaults to now when unset.</summary>
    public DateTime? OccurredAt { get; init; }

    /// <summary>
    /// Optional idempotency key (unique per tenant). A repeated recording with the
    /// same key is treated as the already-stored event, so at-least-once emitters
    /// don't double-count.
    /// </summary>
    public string? IdempotencyKey { get; init; }
}

/// <summary>
/// The single entry point other modules use to record a metric event. This is the
/// public contract of the Analytics Event Foundation (2A-11): callers depend only on
/// this Core interface and <see cref="RecordAnalyticsEvent"/>, never on Analytics
/// entities, DbContext, or projections.
///
/// Promoted from `Analytics.Application.Recording` to `Core.Application.Abstractions`
/// (D-12, Wave 2B Slice 0) so every module can depend on it without a lateral
/// module-to-module `ProjectReference` — the same pattern as <see cref="IFeatureChecker"/>.
///
/// Unlike <see cref="ISiteReader"/>/<see cref="IContactReader"/>/<see cref="IStaffReader"/>,
/// a durable no-op fallback is acceptable here (D-25): a missed analytics event has no
/// correctness or tenant-isolation consequence, unlike a missed identity/tenancy check.
/// </summary>
public interface IAnalyticsRecorder
{
    /// <summary>
    /// Record a metric event for the current tenant. Returns the stored event's id on
    /// success (the existing id when an idempotent duplicate is detected), or a
    /// validation error when the event name is missing or the subject entity-type key
    /// is not registered.
    /// </summary>
    Task<Result<Guid>> RecordAsync(RecordAnalyticsEvent evt, CancellationToken ct = default);
}

/// <summary>
/// Approved durable no-op (D-25): used only when Analytics is legitimately not
/// deployed. Always reports success without recording anything — telemetry
/// degradation is an acceptable trade-off Wave 2B may make; silently degrading
/// identity/tenancy validation is not, which is why this fallback exists for
/// <see cref="IAnalyticsRecorder"/> alone and not for the three validation readers.
/// </summary>
public sealed class NoOpAnalyticsRecorder : IAnalyticsRecorder
{
    public Task<Result<Guid>> RecordAsync(
        RecordAnalyticsEvent evt,
        CancellationToken ct = default
    ) => Task.FromResult(Result.Success(Guid.Empty));
}
