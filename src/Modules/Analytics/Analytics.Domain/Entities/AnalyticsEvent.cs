using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Analytics.Domain.Entities;

/// <summary>
/// An append-only, tenant-scoped analytics metric event — the atomic fact any
/// module records when something measurable happens (a booking created, a
/// session attended, a fee collected). Analytics never couples to another
/// module's schema: the subject is referenced polymorphically by a stable
/// entity-type key (from the cross-module Entity-Type Registry, 2A-08) plus the
/// subject id — never a foreign key.
///
/// Events are immutable facts: once written they are never updated or deleted
/// (no soft-delete workflow). Downstream operational metrics are derived from
/// them via projections (see <see cref="AnalyticsDailyMetric"/>), and later
/// waves (2B-12 Facility Analytics, 2C-13 Academy Analytics, 2D-11 Football
/// Reports) build their read models on this same event stream.
/// </summary>
public class AnalyticsEvent : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Stable metric-event name in "{module}.{event}" form, e.g.
    /// "booking.created" or "academy.attendance.recorded". Together with
    /// <see cref="SchemaVersion"/> this is the metric-event contract other
    /// modules and dashboards depend on.
    /// </summary>
    public string EventName { get; set; } = null!;

    /// <summary>Schema version of the payload for this event name (starts at 1).</summary>
    public int SchemaVersion { get; set; } = 1;

    /// <summary>The module that emitted the event (matches the Module Registry name).</summary>
    public string SourceModule { get; set; } = null!;

    /// <summary>
    /// Stable entity-type key of the subject this event is about, e.g.
    /// "facility.booking" (validated against IEntityTypeRegistry). Null for a
    /// tenant-wide event not tied to a specific entity.
    /// </summary>
    public string? SubjectEntityTypeKey { get; set; }

    /// <summary>Id of the subject entity in its own module (no cross-module FK).</summary>
    public Guid? SubjectEntityId { get; set; }

    /// <summary>Identity actor id that caused the event (id reference, not FK). Null = system/automated.</summary>
    public Guid? ActorId { get; set; }

    /// <summary>
    /// Correlation id grouping events that belong to the same logical operation
    /// (e.g. one HTTP request or one saga). Enables tracing a metric back to its
    /// originating flow across modules.
    /// </summary>
    public Guid? CorrelationId { get; set; }

    /// <summary>
    /// Optional numeric measure carried by the event (amount collected, minutes
    /// attended, seats booked). Null when the event is a pure count/occurrence.
    /// </summary>
    public decimal? Value { get; set; }

    /// <summary>Optional unit for <see cref="Value"/>, e.g. "EGP", "minutes", "seats".</summary>
    public string? Unit { get; set; }

    /// <summary>
    /// Optional JSON payload with additional, non-sensitive dimensions for the
    /// event. Must never carry PII or secrets — analytics events are broadly
    /// readable operational facts.
    /// </summary>
    [AuditRedacted]
    public string? PayloadJson { get; set; }

    /// <summary>When the measured thing actually happened (UTC), set by the emitter.</summary>
    public DateTime OccurredAt { get; set; }

    /// <summary>
    /// Caller-supplied idempotency key. When present it is unique per tenant, so
    /// a retried emit collapses to a single stored event (at-least-once emitters
    /// stay exactly-once in the store).
    /// </summary>
    public string? IdempotencyKey { get; set; }
}
