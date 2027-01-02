using Core.Application.Abstractions.Connections;

namespace Entitlements.Application.Abstractions;

/// <summary>
/// Checks owner-record readiness for one explicit gateway account. Success is a snapshot,
/// never a grant to charge, refund, refresh tokens or reuse credentials.
/// </summary>
public interface ITenantGatewayReadiness
{
    /// <summary>Evaluate a versioned readiness request without contacting a provider.</summary>
    Task<ConnectorOperationResult> CheckAsync(
        ConnectorOperationContext context,
        CancellationToken ct = default
    );
}
