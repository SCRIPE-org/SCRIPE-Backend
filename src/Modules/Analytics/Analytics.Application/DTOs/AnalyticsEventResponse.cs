namespace Analytics.Application.DTOs;

/// <summary>
/// Read model for a single recorded analytics event (operator-facing event
/// stream view). Ids are surfaced encrypted.
/// </summary>
public sealed record AnalyticsEventResponse(
    string Id,
    string EventName,
    int SchemaVersion,
    string SourceModule,
    string? SubjectEntityTypeKey,
    Guid? SubjectEntityId,
    Guid? ActorId,
    Guid? CorrelationId,
    decimal? Value,
    string? Unit,
    DateTime OccurredAt,
    DateTime CreatedAt
);
