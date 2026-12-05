// FILE-EXCEPTION: file length

using Core.Application.Abstractions.Payment;
using Core.Application.Helpers;
using Core.Application.Settings;
using Entitlements.Application.Constants;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Stripe;
using Stripe.BillingPortal;
using Stripe.Checkout;

namespace Entitlements.Infrastructure.Payment;

/// <summary>
/// Stripe implementation of <see cref="IPaymentGateway"/>.
/// Uses the Stripe.net SDK for all payment operations.
///
/// PCI Compliance: This gateway uses Stripe Checkout (hosted) and Customer Portal,
/// ensuring raw card data never touches our servers (SAQ A compliance).
/// </summary>
public class StripePaymentGateway : IPaymentGateway
{
    private readonly StripeSettings _settings;
    private readonly BrandingSettings _branding;
    private readonly ILogger<StripePaymentGateway> _logger;

    public string GatewayName => "Stripe";

    public StripePaymentGateway(
        IOptions<StripeSettings> settings,
        IOptions<BrandingSettings> branding,
        ILogger<StripePaymentGateway> logger
    )
    {
        _settings = settings.Value;
        _branding = branding.Value;
        _logger = logger;
        // M-05: StripeConfiguration.ApiKey is now set once at startup in DependencyInjection.cs
    }

    /// <inheritdoc />
    public async Task<CheckoutSessionResult> CreateCheckoutSessionAsync(
        CheckoutRequest request,
        CancellationToken ct = default
    )
    {
        EnsureEnabled();

        _logger.LogInformation(
            "Creating Stripe checkout session for Subscription {SubscriptionId}, Edition {EditionName}",
            request.SubscriptionId,
            request.EditionName
        );

        var isLifetime = request.BillingInterval.Equals(
            "lifetime",
            StringComparison.OrdinalIgnoreCase
        );

        // Self-service signup path (R9-compliant): reference the pre-synced catalog Price
        // so coupon applies_to.products scoping works. Legacy/admin path: ad-hoc price data.
        var lineItem = !string.IsNullOrEmpty(request.GatewayPriceId)
            ? new Stripe.Checkout.SessionLineItemOptions
            {
                Price = request.GatewayPriceId,
                Quantity = 1,
            }
            : new Stripe.Checkout.SessionLineItemOptions
            {
                PriceData = new Stripe.Checkout.SessionLineItemPriceDataOptions
                {
                    Currency = request.Currency.ToLowerInvariant(),
                    ProductData = new Stripe.Checkout.SessionLineItemPriceDataProductDataOptions
                    {
                        Name = request.EditionName,
                        Description =
                            $"{_branding.PlatformName} {request.EditionName} Subscription",
                    },
                    UnitAmount = request.AmountInSmallestUnit,
                    Recurring = isLifetime
                        ? null
                        : new Stripe.Checkout.SessionLineItemPriceDataRecurringOptions
                        {
                            Interval = request.BillingInterval.ToLowerInvariant(),
                        },
                },
                Quantity = 1,
            };

        var metadata = new Dictionary<string, string>(request.Metadata);
        AddStandardCheckoutMetadata(metadata, _branding.MetricsPrefix, request);
        AddStandardCheckoutMetadata(metadata, _settings.MetadataPrefix, request);

        var options = new Stripe.Checkout.SessionCreateOptions
        {
            Mode = isLifetime ? "payment" : "subscription",
            CustomerEmail = string.IsNullOrEmpty(request.GatewayCustomerId)
                ? request.CustomerEmail
                : null,
            Customer = !string.IsNullOrEmpty(request.GatewayCustomerId)
                ? request.GatewayCustomerId
                : null,
            LineItems = new List<Stripe.Checkout.SessionLineItemOptions> { lineItem },
            SuccessUrl = !string.IsNullOrEmpty(request.SuccessUrl)
                ? request.SuccessUrl
                : _settings.SuccessUrl,
            CancelUrl = !string.IsNullOrEmpty(request.CancelUrl)
                ? request.CancelUrl
                : _settings.CancelUrl,
            Metadata = metadata,
        };

        // Self-service trial: card collected now, first charge at trial end (Stripe-native trial).
        if (request.TrialPeriodDays is > 0 && !isLifetime)
        {
            options.SubscriptionData = new Stripe.Checkout.SessionSubscriptionDataOptions
            {
                TrialPeriodDays = request.TrialPeriodDays.Value,
            };
        }

        // Self-service signup: promo codes are entered ONLY on the Stripe page.
        // Admin payment links keep this false (their amount already bakes in a discount —
        // enabling it would allow stacking a second discount on top).
        if (request.AllowPromotionCodes)
        {
            options.AllowPromotionCodes = true;
        }

        // For "payment" mode (Lifetime), we want to generate an invoice automatically
        if (isLifetime)
        {
            options.InvoiceCreation = new Stripe.Checkout.SessionInvoiceCreationOptions
            {
                Enabled = true,
            };
        }

        try
        {
            var service = new Stripe.Checkout.SessionService();
            var requestOptions = string.IsNullOrWhiteSpace(request.IdempotencyKey)
                ? null
                : new RequestOptions { IdempotencyKey = request.IdempotencyKey };

            var session = await service.CreateAsync(options, requestOptions, cancellationToken: ct);

            _logger.LogInformation(
                "Stripe checkout session created: {SessionId} for Subscription {SubscriptionId}",
                session.Id,
                request.SubscriptionId
            );

            return new CheckoutSessionResult
            {
                SessionId = session.Id,
                Url = session.Url,
                GatewayCustomerId = session.CustomerId,
                // L-12: Capture session expiry for frontend countdown timer
                ExpiresAt = session.ExpiresAt,
            };
        }
        catch (StripeException ex)
        {
            _logger.LogError(
                ex,
                "Stripe checkout session creation failed for Subscription {SubscriptionId}: {Message}",
                request.SubscriptionId,
                ex.Message
            );
            throw;
        }
    }

    /// <inheritdoc />
    public async Task<PaymentLinkResult> CreatePaymentLinkAsync(
        PaymentLinkRequest request,
        CancellationToken ct = default
    )
    {
        EnsureEnabled();

        _logger.LogInformation(
            "Creating Stripe payment link for Subscription {SubscriptionId}",
            request.SubscriptionId
        );

        try
        {
            var priceOptions = new PriceCreateOptions
            {
                Currency = request.Currency.ToLowerInvariant(),
                UnitAmount = request.AmountInSmallestUnit,
                ProductData = new PriceProductDataOptions { Name = request.EditionName },
            };

            // Only set Recurring for subscription-based pricing (not one-time/lifetime)
            if (!request.IsOneTime)
            {
                priceOptions.Recurring = new PriceRecurringOptions
                {
                    Interval = request.BillingInterval.ToLowerInvariant(),
                };
            }

            var priceService = new PriceService();
            var price = await priceService.CreateAsync(priceOptions, cancellationToken: ct);

            // Then create the payment link using that price
            var linkService = new PaymentLinkService();
            var link = await linkService.CreateAsync(
                new PaymentLinkCreateOptions
                {
                    LineItems = new List<PaymentLinkLineItemOptions>
                    {
                        new() { Price = price.Id, Quantity = 1 },
                    },
                    Metadata = new Dictionary<string, string>(request.Metadata)
                    {
                        [StripeMetadataKeys.SubscriptionId(_settings.MetadataPrefix)] =
                            request.SubscriptionId.ToString(),
                    },
                },
                cancellationToken: ct
            );

            _logger.LogInformation(
                "Stripe payment link created: {LinkId} for Subscription {SubscriptionId}",
                link.Id,
                request.SubscriptionId
            );

            return new PaymentLinkResult { Url = link.Url, LinkId = link.Id };
        }
        catch (StripeException ex)
        {
            _logger.LogError(
                ex,
                "Stripe payment link creation failed for Subscription {SubscriptionId}: {Message}",
                request.SubscriptionId,
                ex.Message
            );
            throw;
        }
    }

    /// <inheritdoc />
    public async Task<PortalSessionResult> CreatePortalSessionAsync(
        string gatewayCustomerId,
        string returnUrl,
        CancellationToken ct = default
    )
    {
        EnsureEnabled();

        if (string.IsNullOrWhiteSpace(gatewayCustomerId))
            throw new ArgumentException(
                "Gateway customer ID is required for portal session.",
                nameof(gatewayCustomerId)
            );

        _logger.LogInformation(
            "Creating Stripe portal session for Customer {CustomerId}",
            gatewayCustomerId
        );

        try
        {
            var service = new Stripe.BillingPortal.SessionService();
            var session = await service.CreateAsync(
                new Stripe.BillingPortal.SessionCreateOptions
                {
                    Customer = gatewayCustomerId,
                    ReturnUrl = !string.IsNullOrEmpty(returnUrl)
                        ? returnUrl
                        : _settings.PortalReturnUrl,
                },
                cancellationToken: ct
            );

            _logger.LogInformation(
                "Stripe portal session created: {SessionId} for Customer {CustomerId}",
                session.Id,
                gatewayCustomerId
            );

            return new PortalSessionResult { Url = session.Url, SessionId = session.Id };
        }
        catch (StripeException ex)
        {
            _logger.LogError(
                ex,
                "Stripe portal session creation failed for Customer {CustomerId}: {Message}",
                gatewayCustomerId,
                ex.Message
            );
            throw;
        }
    }

    /// <inheritdoc />
    public async Task<bool> CancelSubscriptionAsync(
        string gatewaySubscriptionId,
        bool immediately = false,
        CancellationToken ct = default
    )
    {
        EnsureEnabled();

        if (string.IsNullOrWhiteSpace(gatewaySubscriptionId))
            throw new ArgumentException(
                "Gateway subscription ID is required.",
                nameof(gatewaySubscriptionId)
            );

        _logger.LogInformation(
            "Cancelling Stripe subscription {SubscriptionId}, Immediately: {Immediately}",
            gatewaySubscriptionId,
            immediately
        );

        try
        {
            var service = new SubscriptionService();

            if (immediately)
            {
                await service.CancelAsync(gatewaySubscriptionId, cancellationToken: ct);
            }
            else
            {
                // Cancel at period end — subscription remains active until current billing cycle ends
                await service.UpdateAsync(
                    gatewaySubscriptionId,
                    new SubscriptionUpdateOptions { CancelAtPeriodEnd = true },
                    cancellationToken: ct
                );
            }

            _logger.LogInformation(
                "Stripe subscription {SubscriptionId} cancellation processed",
                gatewaySubscriptionId
            );

            return true;
        }
        catch (StripeException ex)
        {
            _logger.LogError(
                ex,
                "Stripe subscription cancellation failed for {SubscriptionId}: {Message}",
                gatewaySubscriptionId,
                ex.Message
            );
            return false;
        }
    }

    /// <inheritdoc />
    public Task<WebhookVerificationResult> VerifyWebhookAsync(
        string payload,
        string signatureHeader,
        CancellationToken ct = default
    )
    {
        EnsureEnabled();

        if (string.IsNullOrWhiteSpace(payload))
            throw new ArgumentException("Webhook payload is required.", nameof(payload));

        if (string.IsNullOrWhiteSpace(signatureHeader))
            throw new ArgumentException(
                "Webhook signature header is required.",
                nameof(signatureHeader)
            );

        try
        {
            // Verify the webhook signature using Stripe's built-in HMAC verification
            var stripeEvent = EventUtility.ConstructEvent(
                payload,
                signatureHeader,
                _settings.WebhookSecret
            );

            // Extract metadata from the event data
            var metadata = new Dictionary<string, string>();
            metadata["stripe_event_created_utc"] = stripeEvent
                .Created.ToUniversalTime()
                .ToString("O");
            if (stripeEvent.Data.Object is Stripe.Checkout.Session session)
            {
                if (session.Metadata != null)
                {
                    foreach (var kvp in session.Metadata)
                        metadata[kvp.Key] = kvp.Value;
                }
                // Extract Stripe IDs from the Session object properties
                // The session ID itself is the correlation key for self-service signups (R9):
                // it is matched against TenantSubscription.GatewayCheckoutSessionId server-side.
                if (!string.IsNullOrEmpty(session.Id))
                    metadata["stripe_checkout_session_id"] = session.Id;
                if (!string.IsNullOrEmpty(session.Mode))
                    metadata["stripe_session_mode"] = session.Mode;
                if (!string.IsNullOrEmpty(session.PaymentStatus))
                    metadata["stripe_payment_status"] = session.PaymentStatus;
                if (!string.IsNullOrEmpty(session.Currency))
                    metadata["currency"] = session.Currency;
                if (session.TotalDetails?.AmountDiscount > 0)
                    metadata["amount_discount"] = CurrencyHelper
                        .FromSmallestUnit(
                            session.TotalDetails.AmountDiscount,
                            session.Currency ?? "usd"
                        )
                        .ToString("F2");
                if (session.AmountTotal.HasValue)
                    metadata["amount_total"] = CurrencyHelper
                        .FromSmallestUnit(session.AmountTotal.Value, session.Currency ?? "usd")
                        .ToString("F2");
                if (!string.IsNullOrEmpty(session.CustomerId))
                    metadata["stripe_customer_id"] = session.CustomerId;
                if (!string.IsNullOrEmpty(session.PaymentIntentId))
                    metadata["stripe_payment_intent_id"] = session.PaymentIntentId;
                if (session.Subscription is Stripe.Subscription sessionSub)
                    metadata["stripe_subscription_id"] = sessionSub.Id;
                else if (!string.IsNullOrEmpty(session.SubscriptionId))
                    metadata["stripe_subscription_id"] = session.SubscriptionId;
                if (!string.IsNullOrEmpty(session.InvoiceId))
                    metadata["stripe_invoice_id"] = session.InvoiceId;
            }
            else if (stripeEvent.Data.Object is Invoice invoice)
            {
                if (invoice.Metadata != null)
                {
                    foreach (var kvp in invoice.Metadata)
                        metadata[kvp.Key] = kvp.Value;
                }
                if (!string.IsNullOrEmpty(invoice.Id))
                    metadata["stripe_invoice_id"] = invoice.Id;
                metadata["stripe_customer_id"] = invoice.CustomerId ?? string.Empty;
                if (!string.IsNullOrEmpty(invoice.Currency))
                    metadata["currency"] = invoice.Currency;
                metadata["amount_paid"] = CurrencyHelper
                    .FromSmallestUnit(invoice.AmountPaid, invoice.Currency ?? "usd")
                    .ToString("F2");
                // Stripe v51+: SubscriptionId moved to Parent.SubscriptionDetails.Subscription
                if (invoice.Parent?.Type == "subscription_details")
                {
                    metadata["stripe_subscription_id"] = invoice
                        .Parent
                        .SubscriptionDetails
                        ?.Subscription
                        ?.Id
                        ?? string.Empty;
                }
            }
            else if (stripeEvent.Data.Object is Subscription subscription)
            {
                if (subscription.Metadata != null)
                {
                    foreach (var kvp in subscription.Metadata)
                        metadata[kvp.Key] = kvp.Value;
                }
                if (!string.IsNullOrEmpty(subscription.Id))
                    metadata["stripe_subscription_id"] = subscription.Id;
                metadata["stripe_customer_id"] = subscription.CustomerId ?? string.Empty;
                if (!string.IsNullOrEmpty(subscription.Status))
                    metadata["stripe_status"] = subscription.CancelAtPeriodEnd
                        ? "canceling"
                        : subscription.Status;
            }
            else if (stripeEvent.Data.Object is PaymentIntent paymentIntent)
            {
                // payment_intent.succeeded / payment_intent.created — Extract PI metadata
                // This is CRITICAL for Connect destination charges where scr_user_sub_id
                // lives in the PaymentIntent metadata set by the simulator.
                if (paymentIntent.Metadata != null)
                {
                    foreach (var kvp in paymentIntent.Metadata)
                        metadata[kvp.Key] = kvp.Value;
                }
                if (!string.IsNullOrEmpty(paymentIntent.CustomerId))
                    metadata["stripe_customer_id"] = paymentIntent.CustomerId;
                if (!string.IsNullOrEmpty(paymentIntent.Id))
                    metadata["stripe_payment_intent_id"] = paymentIntent.Id;
                if (!string.IsNullOrEmpty(paymentIntent.Currency))
                    metadata["currency"] = paymentIntent.Currency;
                metadata["amount_received"] = CurrencyHelper
                    .FromSmallestUnit(paymentIntent.AmountReceived, paymentIntent.Currency ?? "usd")
                    .ToString("F2");
            }
            else if (stripeEvent.Data.Object is Charge charge)
            {
                // charge.succeeded / charge.refunded — Extract charge metadata
                if (charge.Metadata != null)
                {
                    foreach (var kvp in charge.Metadata)
                        metadata[kvp.Key] = kvp.Value;
                }
                if (!string.IsNullOrEmpty(charge.CustomerId))
                    metadata["stripe_customer_id"] = charge.CustomerId;
                if (!string.IsNullOrEmpty(charge.Id))
                    metadata["stripe_charge_id"] = charge.Id;
                if (!string.IsNullOrEmpty(charge.Currency))
                    metadata["currency"] = charge.Currency;
                if (charge.AmountRefunded > 0)
                    metadata["amount_refunded"] = CurrencyHelper
                        .FromSmallestUnit(charge.AmountRefunded, charge.Currency ?? "usd")
                        .ToString("F2");
            }

            _logger.LogInformation(
                "Stripe webhook verified: EventType={EventType}, EventId={EventId}",
                stripeEvent.Type,
                stripeEvent.Id
            );

            return Task.FromResult(
                new WebhookVerificationResult
                {
                    IsValid = true,
                    EventType = stripeEvent.Type,
                    EventId = stripeEvent.Id,
                    RawJson = payload,
                    Metadata = metadata,
                }
            );
        }
        catch (StripeException ex)
        {
            _logger.LogWarning(ex, "Stripe webhook verification failed: {Message}", ex.Message);

            return Task.FromResult(
                new WebhookVerificationResult
                {
                    IsValid = false,
                    EventType = string.Empty,
                    EventId = string.Empty,
                    RawJson = payload,
                }
            );
        }
    }

    /// <inheritdoc />
    public async Task<CreateCustomerResult> CreateCustomerAsync(
        string email,
        string name,
        Dictionary<string, string>? metadata = null,
        CancellationToken ct = default
    )
    {
        EnsureEnabled();

        _logger.LogInformation("Creating Stripe customer");

        try
        {
            var service = new CustomerService();
            var customer = await service.CreateAsync(
                new CustomerCreateOptions
                {
                    Email = email,
                    Name = name,
                    Metadata = metadata,
                },
                cancellationToken: ct
            );

            _logger.LogInformation("Stripe customer created: {CustomerId}", customer.Id);

            return new CreateCustomerResult { CustomerId = customer.Id };
        }
        catch (StripeException ex)
        {
            _logger.LogError(ex, "Stripe customer creation failed: {Message}", ex.Message);
            throw;
        }
    }

    /// <inheritdoc />
    public async Task<bool> VerifyConnectionAsync(CancellationToken ct = default)
    {
        EnsureEnabled();

        try
        {
            var service = new CustomerService();
            // Perform a minimal, non-mutating request to verify the API key
            await service.ListAsync(new CustomerListOptions { Limit = 1 }, cancellationToken: ct);
            return true;
        }
        catch (StripeException ex)
        {
            _logger.LogWarning(ex, "Stripe connection verification failed: {Message}", ex.Message);
            return false;
        }
    }

    /// <inheritdoc />
    public async Task<GatewayCheckoutSessionInfo?> GetCheckoutSessionAsync(
        string sessionId,
        CancellationToken ct = default
    )
    {
        EnsureEnabled();

        if (string.IsNullOrWhiteSpace(sessionId))
            return null;

        try
        {
            var service = new Stripe.Checkout.SessionService();
            var session = await service.GetAsync(sessionId, cancellationToken: ct);
            if (session == null)
                return null;

            var metadata = new Dictionary<string, string>();
            if (session.Metadata != null)
            {
                foreach (var kvp in session.Metadata)
                    metadata[kvp.Key] = kvp.Value;
            }

            return new GatewayCheckoutSessionInfo
            {
                SessionId = session.Id,
                Status = session.Status ?? string.Empty, // open | complete | expired
                PaymentStatus = session.PaymentStatus, // paid | unpaid | no_payment_required
                Url = session.Url, // null once not open
                GatewaySubscriptionId = session.SubscriptionId,
                GatewayCustomerId = session.CustomerId,
                GatewayPaymentIntentId = session.PaymentIntentId,
                GatewayInvoiceId = session.InvoiceId,
                Mode = session.Mode,
                Currency = session.Currency,
                AmountTotal = session.AmountTotal.HasValue
                    ? CurrencyHelper.FromSmallestUnit(
                        session.AmountTotal.Value,
                        session.Currency ?? "usd"
                    )
                    : null,
                AmountDiscount =
                    session.TotalDetails?.AmountDiscount > 0
                        ? CurrencyHelper.FromSmallestUnit(
                            session.TotalDetails.AmountDiscount,
                            session.Currency ?? "usd"
                        )
                        : null,
                Metadata = metadata,
            };
        }
        catch (StripeException ex)
        {
            _logger.LogWarning(
                ex,
                "Stripe checkout session read-back failed for {SessionId}: {Message}",
                sessionId,
                ex.Message
            );
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<GatewaySubscriptionInfo?> GetSubscriptionAsync(
        string gatewaySubscriptionId,
        CancellationToken ct = default
    )
    {
        EnsureEnabled();

        if (string.IsNullOrWhiteSpace(gatewaySubscriptionId))
            return null;

        try
        {
            var service = new SubscriptionService();
            var sub = await service.GetAsync(gatewaySubscriptionId, cancellationToken: ct);
            if (sub == null)
                return null;

            return new GatewaySubscriptionInfo
            {
                SubscriptionId = sub.Id,
                Status = sub.Status ?? string.Empty,
                TrialEnd = sub.TrialEnd,
                CurrentPeriodEnd = sub.Items?.Data?.FirstOrDefault()?.CurrentPeriodEnd,
            };
        }
        catch (StripeException ex)
        {
            _logger.LogWarning(
                ex,
                "Stripe subscription read-back failed for {SubscriptionId}: {Message}",
                gatewaySubscriptionId,
                ex.Message
            );
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<bool> ExpireCheckoutSessionAsync(
        string sessionId,
        CancellationToken ct = default
    )
    {
        EnsureEnabled();

        if (string.IsNullOrWhiteSpace(sessionId))
            return false;

        try
        {
            var service = new Stripe.Checkout.SessionService();
            await service.ExpireAsync(sessionId, cancellationToken: ct);
            _logger.LogInformation("Stripe checkout session {SessionId} expired", sessionId);
            return true;
        }
        catch (StripeException ex)
        {
            // Already expired/complete sessions throw — treat as best-effort success for cleanup flows
            _logger.LogWarning(
                ex,
                "Stripe checkout session expiry failed for {SessionId}: {Message}",
                sessionId,
                ex.Message
            );
            return false;
        }
    }

    /// <summary>
    /// Ensures Stripe integration is enabled. Throws if disabled.
    /// </summary>
    private void EnsureEnabled()
    {
        if (!_settings.Enabled)
        {
            throw new InvalidOperationException(
                "Stripe payment gateway is not enabled. Set 'Stripe:Enabled' to true in appsettings.json "
                    + "and provide valid API keys."
            );
        }

        if (string.IsNullOrWhiteSpace(_settings.SecretKey))
        {
            throw new InvalidOperationException(
                "Stripe SecretKey is not configured. Set 'Stripe:SecretKey' in appsettings.json."
            );
        }
    }

    private static void AddStandardCheckoutMetadata(
        Dictionary<string, string> metadata,
        string? prefix,
        CheckoutRequest request
    )
    {
        if (string.IsNullOrWhiteSpace(prefix))
            return;

        var normalizedPrefix = prefix.Trim();
        metadata.TryAdd(
            StripeMetadataKeys.SubscriptionId(normalizedPrefix),
            request.SubscriptionId.ToString()
        );
        metadata.TryAdd(StripeMetadataKeys.TenantId(normalizedPrefix), request.TenantId.ToString());
        metadata.TryAdd(
            StripeMetadataKeys.EditionId(normalizedPrefix),
            request.EditionId.ToString()
        );
    }
}
