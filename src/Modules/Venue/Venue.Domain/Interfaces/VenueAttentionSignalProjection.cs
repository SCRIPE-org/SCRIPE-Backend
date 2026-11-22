namespace Venue.Domain.Interfaces;

/// <summary>
/// Read-only operational attention signal fact projection returned by the attention repository.
/// </summary>
/// <param name="Kind">Category of attention signal detected.</param>
/// <param name="Severity">Operational urgency level.</param>
/// <param name="ResourceId">Affected schedulable resource identifier.</param>
/// <param name="ResourceName">Display name of the affected schedulable resource.</param>
/// <param name="ReservationId">Optional conflicting reservation identifier.</param>
/// <param name="BlockId">Optional conflicting blackout or maintenance block identifier.</param>
/// <param name="StartUtc">Optional conflict window start timestamp (UTC).</param>
/// <param name="EndUtc">Optional conflict window end timestamp (UTC).</param>
/// <param name="OccurredAtUtc">Timestamp (UTC) when the signal condition takes effect or was observed.</param>
public sealed record VenueAttentionSignalProjection(
    VenueAttentionSignalKind Kind,
    VenueAttentionSeverity Severity,
    Guid ResourceId,
    string ResourceName,
    Guid? ReservationId,
    Guid? BlockId,
    DateTime? StartUtc,
    DateTime? EndUtc,
    DateTime OccurredAtUtc
);
