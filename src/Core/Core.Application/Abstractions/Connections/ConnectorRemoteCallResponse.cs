namespace Core.Application.Abstractions.Connections;

/// <summary>
/// Normalized response returned by an outbound connector remote call attempt.
/// </summary>
public sealed record ConnectorRemoteCallResponse(
    ConnectorRemoteCallOutcomeKind OutcomeKind,
    int? HttpStatusCode = null,
    TimeSpan? RetryAfter = null,
    ConnectionHealthFailureCategory FailureCategory = ConnectionHealthFailureCategory.None,
    string? SanitizedDiagnosticCode = null
);
