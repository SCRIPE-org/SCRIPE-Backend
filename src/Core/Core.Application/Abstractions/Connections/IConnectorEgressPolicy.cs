namespace Core.Application.Abstractions.Connections;

/// <summary>
/// Enforces CON-DEC-07 connector egress/SSRF validation, outbound metadata minimization/redaction,
/// and untrusted provider response verification.
/// </summary>
public interface IConnectorEgressPolicy
{
    /// <summary>Validates target URL scheme, userinfo, and DNS/IP egress rules.</summary>
    Task<ConnectorEgressTargetResult> ValidateEgressUrlAsync(
        string? url,
        ConnectorEgressValidationOptions? options = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Minimizes outbound metadata to <paramref name="allowedFields"/> and redacts sensitive
    /// field names or credential-shaped values.
    /// </summary>
    IReadOnlyDictionary<string, string?> MinimizeAndRedactOutboundMetadata(
        IReadOnlyDictionary<string, string?> metadata,
        IReadOnlySet<string> allowedFields
    );

    /// <summary>
    /// Validates an untrusted JSON payload from a connector provider for bounded byte length,
    /// JSON object integrity, and optional external account identity match.
    /// </summary>
    ConnectorResponseValidationResult ValidateUntrustedJsonResponse(
        string? rawJson,
        string? expectedExternalAccountId = null,
        string? accountIdPropertyName = null,
        int maxResponseBytes = 1024 * 1024
    );
}
