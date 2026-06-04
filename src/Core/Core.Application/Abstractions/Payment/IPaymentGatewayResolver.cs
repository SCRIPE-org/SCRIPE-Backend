using Core.Domain.Enums;

namespace Core.Application.Abstractions.Payment;

/// <summary>
/// Resolves the correct payment gateway by type or tenant preference.
/// Supports global default + per-tenant override.
/// </summary>
public interface IPaymentGatewayResolver
{
    /// <summary>Get the gateway for a specific provider type.</summary>
    /// <exception cref="InvalidOperationException">If the gateway is not enabled.</exception>
    IPaymentGateway Resolve(PaymentGatewayType gatewayType);

    /// <summary>
    /// Get the gateway for a tenant. Resolution chain:
    /// 1. Tenant-specific override (if configured)
    /// 2. Global default gateway
    /// </summary>
    Task<IPaymentGateway> ResolveForTenantAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>Get the default gateway type from configuration.</summary>
    PaymentGatewayType DefaultGatewayType { get; }

    /// <summary>Get all enabled gateway types.</summary>
    IReadOnlyList<PaymentGatewayType> GetEnabledGateways();

    /// <summary>Check if a specific gateway is enabled.</summary>
    bool IsEnabled(PaymentGatewayType gatewayType);
}
