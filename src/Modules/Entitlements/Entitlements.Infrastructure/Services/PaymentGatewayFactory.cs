using Core.Application.Abstractions.Payment;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Entitlements.Infrastructure.Services;

/// <summary>
/// Factory implementation that resolves the correct <see cref="IPaymentGateway"/>
/// based on the configured <see cref="PaymentProvider"/> in appsettings.json.
///
/// Usage:
///   "Payment:Provider" = "Stripe"  → resolves StripePaymentGateway
///   "Payment:Provider" = "PayPal"  → resolves PayPalPaymentGateway
///   "Payment:Provider" = "Manual"  → resolves ManualPaymentGateway
///
/// To add a new provider:
/// 1. Create a class implementing <see cref="IPaymentGateway"/>
/// 2. Register it as a keyed service: services.AddKeyedScoped&lt;IPaymentGateway, MyGateway&gt;("MyProvider")
/// 3. The factory will resolve it automatically
/// </summary>
public class PaymentGatewayFactory : IPaymentGatewayFactory
{
    private readonly IServiceProvider _serviceProvider;
    private readonly PaymentSettings _settings;
    private readonly ILogger<PaymentGatewayFactory> _logger;

    public PaymentGatewayFactory(
        IServiceProvider serviceProvider,
        IOptions<PaymentSettings> settings,
        ILogger<PaymentGatewayFactory> logger)
    {
        _serviceProvider = serviceProvider;
        _settings = settings.Value;
        _logger = logger;
    }

    public PaymentProvider DefaultProvider => _settings.Provider;

    public IReadOnlyList<PaymentProvider> RegisteredProviders =>
    [
        PaymentProvider.Manual,
        PaymentProvider.Stripe,
        PaymentProvider.PayPal,
        PaymentProvider.Paymob,
    ];

    public IPaymentGateway Create()
    {
        return Create(_settings.Provider);
    }

    public IPaymentGateway Create(PaymentProvider provider)
    {
        var key = provider.ToString();
        var gateway = _serviceProvider.GetKeyedService<IPaymentGateway>(key);

        if (gateway is null)
        {
            _logger.LogError(
                "Payment provider '{Provider}' is not registered. Falling back to Manual gateway",
                provider);

            gateway = _serviceProvider.GetKeyedService<IPaymentGateway>(PaymentProvider.Manual.ToString())
                ?? throw new InvalidOperationException(
                    $"Payment provider '{provider}' is not registered and Manual fallback is unavailable. " +
                    $"Register the provider in DI or set 'Payment:Provider' to a valid value.");
        }

        _logger.LogDebug("Resolved payment gateway: {Provider} → {Type}", provider, gateway.GetType().Name);
        return gateway;
    }
}
