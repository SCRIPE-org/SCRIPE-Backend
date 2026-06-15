using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Configuration;
using Stripe.Checkout;

namespace Entitlements.Infrastructure.Services;

/// <summary>
/// Infrastructure implementation of <see cref="IStripeCheckoutService"/>.
/// Creates a Stripe Checkout session for pre-registration platform signups.
///
/// Security note: The Stripe secret key is read from IConfiguration at call-time
/// to respect the key set globally at startup in DependencyInjection.cs (M-05 pattern).
/// </summary>
public class StripeCheckoutService : IStripeCheckoutService
{
    private readonly IConfiguration _config;

    public StripeCheckoutService(IConfiguration config)
    {
        _config = config;
    }

    /// <inheritdoc />
    public async Task<StripeCheckoutResult> CreateCheckoutSessionAsync(
        string editionId,
        string billingCycle,
        string currency,
        decimal amount,
        string contactEmail,
        string? companyName,
        string successUrl,
        string cancelUrl,
        string pendingSessionId,
        CancellationToken ct = default)
    {
        // M-05 note: ApiKey is already set globally at startup via DependencyInjection.cs.
        // This guard is a safety net for environments where the module starts in isolation.
        var secretKey = _config["Stripe:SecretKey"];
        if (!string.IsNullOrWhiteSpace(secretKey))
        {
            Stripe.StripeConfiguration.ApiKey = secretKey;
        }

        if (string.IsNullOrWhiteSpace(Stripe.StripeConfiguration.ApiKey))
            throw new InvalidOperationException(
                "Stripe:SecretKey is not configured. Add it to appsettings.json under Stripe:SecretKey.");

        var lineDescription = companyName is not null ? $"For {companyName}" : null;

        var options = new SessionCreateOptions
        {
            PaymentMethodTypes = new List<string> { "card" },
            Mode = "payment",
            CustomerEmail = contactEmail,
            LineItems = new List<SessionLineItemOptions>
            {
                new()
                {
                    Quantity = 1,
                    PriceData = new SessionLineItemPriceDataOptions
                    {
                        Currency = currency.ToLowerInvariant(),
                        UnitAmountDecimal = amount * 100,
                        ProductData = new SessionLineItemPriceDataProductDataOptions
                        {
                            Name = $"SCRIPE {billingCycle} Plan",
                            Description = lineDescription,
                        },
                    },
                },
            },
            SuccessUrl = successUrl,
            CancelUrl = cancelUrl,
            Metadata = new Dictionary<string, string>
            {
                ["pendingSessionId"] = pendingSessionId,
                ["editionId"] = editionId,
                ["billingCycle"] = billingCycle,
            },
        };

        var service = new SessionService();
        var session = await service.CreateAsync(options, cancellationToken: ct);

        return new StripeCheckoutResult(session.Id, session.Url);
    }
}
