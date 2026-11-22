using System.Security.Cryptography;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Payment;
using Core.Application.Common;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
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
    private readonly ITenantPaymentGatewayContext _tenantGatewayContext;
    private readonly IIdEncryptionService _encryptionService;
    private readonly ILogger<PaymentGatewayResolver> _logger;

    public PaymentGatewayResolver(
        IServiceProvider services,
        IOptions<PaymentGatewaySettings> gatewaySettings,
        IOptions<StripeSettings> stripeSettings,
        IOptions<PayPalSettings> paypalSettings,
        IOptions<PaymobSettings> paymobSettings,
        ITenantPaymentGatewayContext tenantGatewayContext,
        IIdEncryptionService encryptionService,
        ILogger<PaymentGatewayResolver> logger
    )
    {
        _services = services;
        _gatewaySettings = gatewaySettings.Value;
        _stripeSettings = stripeSettings.Value;
        _paypalSettings = paypalSettings.Value;
        _paymobSettings = paymobSettings.Value;
        _tenantGatewayContext = tenantGatewayContext;
        _encryptionService = encryptionService;
        _logger = logger;
    }

    /// <inheritdoc />
    public PaymentGatewayType DefaultGatewayType =>
        Enum.TryParse<PaymentGatewayType>(
            _gatewaySettings.DefaultGateway,
            ignoreCase: true,
            out var result
        )
            ? result
            : PaymentGatewayType.Paymob;

    /// <inheritdoc />
    public IPaymentGateway Resolve(PaymentGatewayType gatewayType)
    {
        var key = gatewayType switch
        {
            PaymentGatewayType.Stripe => "Stripe",
            PaymentGatewayType.PayPal => "PayPal",
            PaymentGatewayType.Paymob => "Paymob",
            PaymentGatewayType.Manual => throw new InvalidOperationException(
                "Manual payment gateway does not support automated payment operations."
            ),
            _ => throw new InvalidOperationException(
                $"Unknown payment gateway type: {gatewayType}"
            ),
        };

        if (!IsEnabled(gatewayType))
        {
            throw new InvalidOperationException(
                $"Payment gateway '{key}' is not enabled. Enable it in appsettings.json."
            );
        }

        var gateway = _services.GetKeyedService<IPaymentGateway>(key);
        if (gateway is null)
        {
            throw new InvalidOperationException(
                $"Payment gateway '{key}' is registered but could not be resolved from DI."
            );
        }

        _logger.LogDebug("Resolved payment gateway: {GatewayName}", gateway.GatewayName);
        return gateway;
    }

    /// <inheritdoc />
    public async Task<IPaymentGateway> ResolveForTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        if (!_gatewaySettings.AllowTenantOverride)
            return Resolve(DefaultGatewayType);

        // 1. Check if the tenant has configured their own payment gateway (Tier 2 functionality)
        var tenantGatewayRepo = _services.GetService<ITenantPaymentGatewayRepository>();
        if (tenantGatewayRepo is not null)
        {
            var tenantGateways = await tenantGatewayRepo.GetByTenantAsync(tenantId, ct);

            // Prefer the gateway configured in their active subscription, otherwise use their first configured gateway
            PaymentGatewayType? preferredGateway = null;

            var subscriptionRepo = _services.GetService<ISubscriptionRepository>();
            if (subscriptionRepo is not null)
            {
                var activeSubs = await subscriptionRepo.GetActiveForTenantAsync(tenantId, ct);
                var activeSub = activeSubs.FirstOrDefault();
                if (activeSub is not null && activeSub.PaymentGateway != DefaultGatewayType)
                {
                    preferredGateway = activeSub.PaymentGateway;
                }
            }

            // Find a matching configured gateway
            var selectedConfig = preferredGateway.HasValue
                ? tenantGateways.FirstOrDefault(g =>
                    g.Gateway == preferredGateway.Value && g.IsEnabled
                )
                : tenantGateways.FirstOrDefault(g => g.IsEnabled);

            if (selectedConfig is not null && IsEnabled(selectedConfig.Gateway))
            {
                try
                {
                    // Decrypt credentials
                    var decryptedApiKey = !string.IsNullOrEmpty(selectedConfig.EncryptedApiKey)
                        ? _encryptionService.DecryptString(selectedConfig.EncryptedApiKey)
                        : string.Empty;
                    var decryptedSecretKey = !string.IsNullOrEmpty(
                        selectedConfig.EncryptedSecretKey
                    )
                        ? _encryptionService.DecryptString(selectedConfig.EncryptedSecretKey)
                        : string.Empty;
                    var decryptedWebhookSecret = !string.IsNullOrEmpty(
                        selectedConfig.EncryptedWebhookSecret
                    )
                        ? _encryptionService.DecryptString(selectedConfig.EncryptedWebhookSecret)
                        : string.Empty;

                    _logger.LogInformation(
                        "Using tenant-provided gateway credentials for {GatewayType} (Tenant: {TenantId})",
                        selectedConfig.Gateway,
                        tenantId
                    );

                    // Inject into the scoped context so HTTP clients can pick it up
                    _tenantGatewayContext.SetOverride(
                        selectedConfig.Gateway,
                        decryptedApiKey,
                        decryptedSecretKey,
                        decryptedWebhookSecret
                    );

                    return Resolve(selectedConfig.Gateway);
                }
                catch (Exception ex) when (ex is CryptographicException or FormatException)
                {
                    // A stale key rotation or corrupted row must not crash every payment
                    // operation routed through this resolver — fall through to the platform
                    // default gateway below instead of throwing.
                    _logger.LogWarning(
                        ex,
                        "Failed to decrypt tenant-provided gateway credentials for {GatewayType} (Tenant: {TenantId}); falling back to platform defaults",
                        selectedConfig.Gateway,
                        tenantId
                    );
                }
            }
        }

        // 2. Fallback to existing logic: check active subscription for a platform-level gateway override
        var subRepo = _services.GetService<ISubscriptionRepository>();
        if (subRepo is not null)
        {
            var activeSubs = await subRepo.GetActiveForTenantAsync(tenantId, ct);
            var activeSub = activeSubs.FirstOrDefault();

            if (activeSub is not null && activeSub.PaymentGateway != DefaultGatewayType)
            {
                _logger.LogDebug(
                    "Tenant {TenantId} has gateway override: {Gateway}",
                    tenantId,
                    activeSub.PaymentGateway
                );

                if (IsEnabled(activeSub.PaymentGateway))
                    return Resolve(activeSub.PaymentGateway);

                _logger.LogWarning(
                    "Tenant {TenantId} gateway override {Gateway} is disabled, falling back to default",
                    tenantId,
                    activeSub.PaymentGateway
                );
            }
        }

        return Resolve(DefaultGatewayType);
    }

    /// <inheritdoc />
    public IReadOnlyList<PaymentGatewayType> GetEnabledGateways()
    {
        var enabled = new List<PaymentGatewayType>();

        if (_paymobSettings.Enabled && _gatewaySettings.PaymobEnabled)
            enabled.Add(PaymentGatewayType.Paymob);
        if (_stripeSettings.Enabled)
            enabled.Add(PaymentGatewayType.Stripe);
        if (_paypalSettings.Enabled && _gatewaySettings.PayPalEnabled)
            enabled.Add(PaymentGatewayType.PayPal);

        // Manual is always available
        enabled.Add(PaymentGatewayType.Manual);

        return enabled.AsReadOnly();
    }

    /// <inheritdoc />
    public bool IsEnabled(PaymentGatewayType gatewayType) =>
        gatewayType switch
        {
            PaymentGatewayType.Stripe => _stripeSettings.Enabled,
            PaymentGatewayType.PayPal => _paypalSettings.Enabled && _gatewaySettings.PayPalEnabled,
            PaymentGatewayType.Paymob => _paymobSettings.Enabled && _gatewaySettings.PaymobEnabled,
            PaymentGatewayType.Manual => true,
            _ => false,
        };
}
