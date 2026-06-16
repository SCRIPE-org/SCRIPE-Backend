using Core.Application.Helpers;
using Core.Application.Settings;
using Entitlements.Application.Constants;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Payment;
using Microsoft.Extensions.Options;
using Stripe;
using Stripe.Checkout;

namespace Entitlements.Infrastructure.Services;

/// <summary>
/// Creates Stripe Checkout sessions for direct pre-registration platform signups.
/// </summary>
public class StripeCheckoutService : IStripeCheckoutService
{
    private readonly StripeSettings _settings;
    private readonly BrandingSettings _branding;

    public StripeCheckoutService(
        IOptions<StripeSettings> settings,
        IOptions<BrandingSettings> branding)
    {
        _settings = settings.Value;
        _branding = branding.Value;
    }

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
        if (!string.IsNullOrWhiteSpace(_settings.SecretKey))
        {
            StripeConfiguration.ApiKey = _settings.SecretKey;
        }

        if (string.IsNullOrWhiteSpace(StripeConfiguration.ApiKey))
            throw new InvalidOperationException(
                "Stripe:SecretKey is not configured. Add it to appsettings.json under Stripe:SecretKey.");

        var normalizedCurrency = currency.Trim().ToLowerInvariant();
        var normalizedBillingCycle = billingCycle.Trim();
        var isLifetime = normalizedBillingCycle.Equals("Lifetime", StringComparison.OrdinalIgnoreCase);
        var interval = normalizedBillingCycle.Equals("Yearly", StringComparison.OrdinalIgnoreCase)
            ? "year"
            : "month";

        var metadataPrefix = string.IsNullOrWhiteSpace(_branding.MetricsPrefix)
            ? "scripe"
            : _branding.MetricsPrefix.Trim();

        var metadata = new Dictionary<string, string>
        {
            [StripeMetadataKeys.CheckoutFlow(metadataPrefix)] = StripeMetadataKeys.DirectSignupFlow,
            [StripeMetadataKeys.PendingSignupSessionId(metadataPrefix)] = pendingSessionId,
            [StripeMetadataKeys.EditionId(metadataPrefix)] = editionId,
            [StripeMetadataKeys.BillingCycle(metadataPrefix)] = normalizedBillingCycle,
            [StripeMetadataKeys.Currency(metadataPrefix)] = normalizedCurrency.ToUpperInvariant(),
        };

        var options = new SessionCreateOptions
        {
            PaymentMethodTypes = new List<string> { "card" },
            Mode = isLifetime ? "payment" : "subscription",
            ClientReferenceId = pendingSessionId,
            CustomerEmail = contactEmail,
            LineItems = new List<SessionLineItemOptions>
            {
                new()
                {
                    Quantity = 1,
                    PriceData = new SessionLineItemPriceDataOptions
                    {
                        Currency = normalizedCurrency,
                        UnitAmount = CurrencyHelper.ToSmallestUnit(amount, normalizedCurrency),
                        Recurring = isLifetime
                            ? null
                            : new SessionLineItemPriceDataRecurringOptions
                            {
                                Interval = interval,
                            },
                        ProductData = new SessionLineItemPriceDataProductDataOptions
                        {
                            Name = $"SCRIPE {normalizedBillingCycle} Plan",
                            Description = string.IsNullOrWhiteSpace(companyName)
                                ? null
                                : $"For {companyName.Trim()}",
                        },
                    },
                },
            },
            SuccessUrl = successUrl,
            CancelUrl = cancelUrl,
            Metadata = metadata,
            SubscriptionData = isLifetime
                ? null
                : new SessionSubscriptionDataOptions
                {
                    Metadata = metadata,
                },
            InvoiceCreation = isLifetime
                ? new SessionInvoiceCreationOptions
                {
                    Enabled = true,
                }
                : null,
        };

        var service = new SessionService();
        var requestOptions = new RequestOptions
        {
            IdempotencyKey = $"signup-checkout-{pendingSessionId}",
        };

        var session = await service.CreateAsync(options, requestOptions, cancellationToken: ct);

        return new StripeCheckoutResult(session.Id, session.Url);
    }
}
