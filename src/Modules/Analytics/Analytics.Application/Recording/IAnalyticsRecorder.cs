using Core.Application.Common;

namespace Analytics.Application.Recording;

/// <summary>
/// The single entry point other modules use to record a metric event. This is
/// the public contract of the Analytics Event Foundation (2A-11): callers
/// depend only on this interface and <see cref="RecordAnalyticsEvent"/>, never
/// on Analytics entities, DbContext, or projections.
///
/// Implementations append the event to the tenant-scoped, append-only event
/// store and fold it into the daily operational projection in a single
/// transaction. Recording is idempotent when an idempotency key is supplied.
/// </summary>
public interface IAnalyticsRecorder
{
    /// <summary>
    /// Record a metric event for the current tenant. Returns the stored event's
    /// id on success (the existing id when an idempotent duplicate is detected),
    /// or a validation error when the event name is missing or the subject
    /// entity-type key is not registered.
    /// </summary>
    Task<Result<Guid>> RecordAsync(RecordAnalyticsEvent evt, CancellationToken ct = default);
}
