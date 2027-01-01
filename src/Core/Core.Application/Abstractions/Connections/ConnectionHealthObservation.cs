namespace Core.Application.Abstractions.Connections;

/// <summary>
/// Timestamped health signal carrying an explicit freshness TTL so stale health never
/// masquerades as healthy per CON-DEC-06.
/// </summary>
public sealed record ConnectionHealthObservation(
    ConnectionHealthStatus Status,
    DateTimeOffset ObservedAtUtc,
    TimeSpan FreshnessTtl,
    ConnectionHealthFailureCategory FailureCategory = ConnectionHealthFailureCategory.None,
    string? DiagnosticCode = null
);
