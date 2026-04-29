using Core.Application.Abstractions.Payment;
using Core.Domain.Enums;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Entitlements.Infrastructure.Payment;

/// <summary>
/// Resolves payment gateways using .NET 8 keyed services.
/// Supports global default + per-tenant override via subscription PaymentGateway field.
/// </summary>
public class PaymentGatewayResolver : IPaymentGatewayResolver
{
    private readonly IServiceProvider _services;
    private readonly PaymentGatewaySettings _gatewaySettings;
    private readonly StripeSettings _stripeSettings;
    private readonly PayPalSettings _paypalSettings;
    private readonly PaymobSettings _paymobSettings;
    private readonly ILogger<PaymentGatewayResolver> _logger;

    public PaymentGatewayResolver(
        IServiceProvider services,
        IOptions<PaymentGatewaySettings> gatewaySettings,
        IOptions<StripeSettings> stripeSettings,
        IOptions<PayPalSettings> paypalSettings,
        IOptions<PaymobSettings> paymobSettings,
        ILogger<PaymentGatewayResolver> logger)
    {
        _services = services;
        _gatewaySettings = gatewaySettings.Value;
        _stripeSettings = stripeSettings.Value;
        _paypalSettings = paypalSettings.Value;
        _paymobSettings = paymobSettings.Value;
        _logger = logger;
    }

    /// <inheritdoc />
    public PaymentGatewayType DefaultGatewayType => Enum.TryParse<PaymentGatewayType>(
        _gatewaySettings.DefaultGateway, ignoreCase: true, out var result)
        ? result
        : PaymentGatewayType.Stripe;

    /// <inheritdoc />
    public IPaymentGateway Resolve(PaymentGatewayType gatewayType)
    {
        var key = gatewayType switch
        {
            PaymentGatewayType.Stripe => "Stripe",
            PaymentGatewayType.PayPal => "PayPal",
            PaymentGatewayType.Paymob => "Paymob",
            PaymentGatewayType.Manual => throw new InvalidOperationException(
                "Manual payment gateway does not support automated payment operations."),
            _ => throw new InvalidOperationException($"Unknown payment gateway type: {gatewayType}"),
        };

        if (!IsEnabled(gatewayType))
        {
            throw new InvalidOperationException(
                $"Payment gateway '{key}' is not enabled. Enable it in appsettings.json.");
        }

        var gateway = _services.GetKeyedService<IPaymentGateway>(key);
        if (gateway is null)
        {
            throw new InvalidOperationException(
                $"Payment gateway '{key}' is registered but could not be resolved from DI.");
        }

        _logger.LogDebug("Resolved payment gateway: {GatewayName}", gateway.GatewayName);
        return gateway;
    }

    /// <inheritdoc />
    public async Task<IPaymentGateway> ResolveForTenantAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (_gatewaySettings.AllowTenantOverride)
        {
            // Check if the tenant has an active subscription with a specific gateway
            var subscriptionRepo = _services.GetService<ISubscriptionRepository>();
            if (subscriptionRepo is not null)
            {
                var activeSubs = await subscriptionRepo
                    .GetActiveForTenantAsync(tenantId, ct);
                var activeSub = activeSubs.FirstOrDefault();

                if (activeSub is not null && activeSub.PaymentGateway != DefaultGatewayType)
                {
                    _logger.LogDebug(
                        "Tenant {TenantId} has gateway override: {Gateway}",
                        tenantId, activeSub.PaymentGateway);

                    if (IsEnabled(activeSub.PaymentGateway))
                        return Resolve(activeSub.PaymentGateway);

                    _logger.LogWarning(
                        "Tenant {TenantId} gateway override {Gateway} is disabled, falling back to default",
                        tenantId, activeSub.PaymentGateway);
                }
            }
        }

        return Resolve(DefaultGatewayType);
    }

    /// <inheritdoc />
    public IReadOnlyList<PaymentGatewayType> GetEnabledGateways()
    {
        var enabled = new List<PaymentGatewayType>();

        if (_stripeSettings.Enabled)
            enabled.Add(PaymentGatewayType.Stripe);
        if (_paypalSettings.Enabled && _gatewaySettings.PayPalEnabled)
            enabled.Add(PaymentGatewayType.PayPal);
        if (_paymobSettings.Enabled && _gatewaySettings.PaymobEnabled)
            enabled.Add(PaymentGatewayType.Paymob);

        // Manual is always available
        enabled.Add(PaymentGatewayType.Manual);

        return enabled.AsReadOnly();
    }

    /// <inheritdoc />
    public bool IsEnabled(PaymentGatewayType gatewayType) => gatewayType switch
    {
        PaymentGatewayType.Stripe => _stripeSettings.Enabled,
        PaymentGatewayType.PayPal => _paypalSettings.Enabled && _gatewaySettings.PayPalEnabled,
        PaymentGatewayType.Paymob => _paymobSettings.Enabled && _gatewaySettings.PaymobEnabled,
        PaymentGatewayType.Manual => true,
        _ => false,
    };
}
