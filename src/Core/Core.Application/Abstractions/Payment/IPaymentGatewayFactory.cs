namespace Core.Application.Abstractions.Payment;

/// <summary>
/// Factory for resolving the active payment gateway based on configuration.
///
/// Resolves <see cref="PaymentProvider"/> from appsettings.json "Payment:Provider"
/// and returns the corresponding <see cref="IPaymentGateway"/> implementation.
///
/// Usage in handlers:
/// <code>
/// var gateway = _factory.Create(); // Uses configured provider
/// var gateway = _factory.Create(PaymentProvider.PayPal); // Force specific provider
/// </code>
///
/// To add a new provider:
/// 1. Add value to <see cref="PaymentProvider"/>
/// 2. Implement <see cref="IPaymentGateway"/>
/// 3. Register in DI container
/// 4. Add case in factory implementation
/// </summary>
public interface IPaymentGatewayFactory
{
    /// <summary>
    /// Creates the payment gateway configured in appsettings.json "Payment:Provider".
    /// </summary>
    IPaymentGateway Create();

    /// <summary>
    /// Creates a specific payment gateway by provider type.
    /// Useful for per-tenant provider overrides or migrations.
    /// </summary>
    IPaymentGateway Create(PaymentProvider provider);

    /// <summary>
    /// Returns the currently configured default provider.
    /// </summary>
    PaymentProvider DefaultProvider { get; }

    /// <summary>
    /// Returns all registered providers (for admin UI listing).
    /// </summary>
    IReadOnlyList<PaymentProvider> RegisteredProviders { get; }
}
