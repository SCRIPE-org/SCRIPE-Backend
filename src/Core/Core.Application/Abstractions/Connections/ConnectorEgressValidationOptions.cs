namespace Core.Application.Abstractions.Connections;

/// <summary>
/// Options controlling connector outbound egress validation, isolated private-route allowlists,
/// outbound field exposure, and untrusted provider response size limits per CON-DEC-07.
/// </summary>
public sealed record ConnectorEgressValidationOptions(
    bool AllowPrivateNetworkOverride = false,
    IReadOnlySet<string>? AllowedPrivateHosts = null,
    int MaxResponseBytes = 1024 * 1024,
    IReadOnlySet<string>? PermittedOutboundFields = null
);
