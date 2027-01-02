namespace Core.Application.Abstractions.Connections;

/// <summary>
/// Result of validating an outbound connector target URL and resolved IPs against SSRF/egress policy.
/// </summary>
public sealed record ConnectorEgressTargetResult(
    bool IsAllowed,
    Uri? ValidatedUri,
    string? RejectionCode,
    string? SafeHostDisplay
);
