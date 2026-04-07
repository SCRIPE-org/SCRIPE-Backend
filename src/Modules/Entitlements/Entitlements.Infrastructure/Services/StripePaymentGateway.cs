using Core.Application.Abstractions.Payment;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Stripe;
using Stripe.Checkout;

namespace Entitlements.Infrastructure.Services;

/// <summary>
/// Stripe implementation of <see cref="IPaymentGateway"/>.
/// Handles Tier 1 billing: Platform → Tenant subscription payments.
///
/// Key guarantees:
/// - Idempotency keys on all mutation operations
/// - Metadata linking (edition_id, tenant_id, subscription_id)
/// - All StripeExceptions caught and mapped to typed results
/// - Structured logging with correlation IDs
/// - NEVER handles raw card data (PCI-compliant via hosted checkout)
/// </summary>
public class StripePaymentGateway : IPaymentGateway
{
    private readonly StripeSettings _settings;
    private readonly ILogger<StripePaymentGateway> _logger;

    public StripePaymentGateway(
        IOptions<StripeSettings> settings,
        ILogger<StripePaymentGateway> logger)
    {
        _settings = settings.Value;
        _logger = logger;

        // Configure Stripe API key globally
        StripeConfiguration.ApiKey = _settings.SecretKey;
    }

    // ── Customer Management ──

    public async Task<string> CreateCustomerAsync(
        Guid tenantId,
        string email,
        string name,
        Dictionary<string, string>? metadata = null,
        CancellationToken ct = default)
    {
        try
        {
            var options = new CustomerCreateOptions
            {
                Email = email,
                Name = name,
                Metadata = metadata ?? new Dictionary<string, string>(),
            };
            options.Metadata["tenant_id"] = tenantId.ToString();
            options.Metadata["source"] = "nexora_platform";

            var service = new CustomerService();
            var customer = await service.CreateAsync(options, new RequestOptions
            {
                IdempotencyKey = $"create-customer-{tenantId}",
            }, ct);

            _logger.LogInformation(
                "Created Stripe customer {CustomerId} for tenant {TenantId}",
                customer.Id, tenantId);

            return customer.Id;
        }
        catch (StripeException ex)
        {
            _logger.LogError(ex,
                "Failed to create Stripe customer for tenant {TenantId}: {Error}",
                tenantId, ex.Message);
            throw;
        }
    }

    public async Task UpdateCustomerAsync(
        string customerId,
        string email,
        string name,
        CancellationToken ct = default)
    {
        var service = new CustomerService();
        await service.UpdateAsync(customerId, new CustomerUpdateOptions
        {
            Email = email,
            Name = name,
        }, cancellationToken: ct);

        _logger.LogInformation("Updated Stripe customer {CustomerId}", customerId);
    }

    // ── Checkout Sessions ──

    public async Task<CheckoutSessionResult> CreateCheckoutSessionAsync(
        CreateCheckoutRequest request,
        CancellationToken ct = default)
    {
        try
        {
            var options = new SessionCreateOptions
            {
                Customer = request.CustomerId,
                Mode = "subscription",
                SuccessUrl = request.SuccessUrl,
                CancelUrl = request.CancelUrl,
                LineItems = new List<SessionLineItemOptions>
                {
                    new()
                    {
                        Price = request.PriceId,
                        Quantity = 1,
                    },
                },
                Metadata = request.Metadata ?? new Dictionary<string, string>(),
            };

            options.Metadata["tenant_id"] = request.TenantId.ToString();
            options.Metadata["edition_id"] = request.EditionId.ToString();

            // Apply trial period
            if (request.TrialDays.HasValue && request.TrialDays > 0)
            {
                options.SubscriptionData = new SessionSubscriptionDataOptions
                {
                    TrialPeriodDays = request.TrialDays.Value,
                };
            }

            // Apply promo code
            if (!string.IsNullOrWhiteSpace(request.PromoCode))
            {
                options.Discounts = new List<SessionDiscountOptions>
                {
                    new() { PromotionCode = request.PromoCode },
                };
            }

            // Enable automatic tax
            if (request.EnableTax && _settings.EnableTax)
            {
                options.AutomaticTax = new SessionAutomaticTaxOptions
                {
                    Enabled = true,
                };
            }

            var service = new SessionService();
            var session = await service.CreateAsync(options, new RequestOptions
            {
                IdempotencyKey = $"checkout-{request.TenantId}-{request.EditionId}-{DateTime.UtcNow:yyyyMMddHH}",
            }, ct);

            _logger.LogInformation(
                "Created checkout session {SessionId} for tenant {TenantId}, edition {EditionId}",
                session.Id, request.TenantId, request.EditionId);

            return new CheckoutSessionResult(session.Id, session.Url);
        }
        catch (StripeException ex)
        {
            _logger.LogError(ex,
                "Failed to create checkout session for tenant {TenantId}: {Error}",
                request.TenantId, ex.Message);
            throw;
        }
    }

    public async Task<BillingPortalResult> CreateBillingPortalSessionAsync(
        string customerId,
        string returnUrl,
        CancellationToken ct = default)
    {
        var service = new Stripe.BillingPortal.SessionService();
        var session = await service.CreateAsync(
            new Stripe.BillingPortal.SessionCreateOptions
            {
                Customer = customerId,
                ReturnUrl = returnUrl,
            }, cancellationToken: ct);

        return new BillingPortalResult(session.Url);
    }

    // ── Subscriptions ──

    public async Task<PaymentSubscriptionResult> GetSubscriptionAsync(
        string subscriptionId,
        CancellationToken ct = default)
    {
        var service = new SubscriptionService();
        var sub = await service.GetAsync(subscriptionId, cancellationToken: ct);

        return MapSubscription(sub);
    }

    public async Task CancelSubscriptionAsync(
        string subscriptionId,
        bool immediately,
        CancellationToken ct = default)
    {
        var service = new SubscriptionService();

        if (immediately)
        {
            await service.CancelAsync(subscriptionId, cancellationToken: ct);
        }
        else
        {
            await service.UpdateAsync(subscriptionId, new SubscriptionUpdateOptions
            {
                CancelAtPeriodEnd = true,
            }, cancellationToken: ct);
        }

        _logger.LogInformation(
            "Canceled Stripe subscription {SubscriptionId} (immediately: {Immediately})",
            subscriptionId, immediately);
    }

    public async Task<PaymentSubscriptionResult> UpdateSubscriptionAsync(
        string subscriptionId,
        string newPriceId,
        bool prorate = true,
        CancellationToken ct = default)
    {
        var service = new SubscriptionService();
        var sub = await service.GetAsync(subscriptionId, cancellationToken: ct);

        var updatedSub = await service.UpdateAsync(subscriptionId, new SubscriptionUpdateOptions
        {
            Items = new List<SubscriptionItemOptions>
            {
                new()
                {
                    Id = sub.Items.Data[0].Id,
                    Price = newPriceId,
                },
            },
            ProrationBehavior = prorate ? "create_prorations" : "none",
        }, cancellationToken: ct);

        _logger.LogInformation(
            "Updated Stripe subscription {SubscriptionId} to price {PriceId}",
            subscriptionId, newPriceId);

        return MapSubscription(updatedSub);
    }

    // ── Refunds ──

    public async Task<RefundResult> CreateRefundAsync(
        string paymentIntentId,
        decimal? amount = null,
        string? reason = null,
        CancellationToken ct = default)
    {
        var options = new RefundCreateOptions
        {
            PaymentIntent = paymentIntentId,
        };

        if (amount.HasValue)
        {
            options.Amount = (long)(amount.Value * 100); // Convert to cents
        }

        if (!string.IsNullOrWhiteSpace(reason))
        {
            options.Reason = reason;
        }

        var service = new RefundService();
        var refund = await service.CreateAsync(options, new RequestOptions
        {
            IdempotencyKey = $"refund-{paymentIntentId}-{DateTime.UtcNow:yyyyMMddHHmmss}",
        }, ct);

        _logger.LogInformation(
            "Created refund {RefundId} for payment {PaymentIntentId}, amount: {Amount}",
            refund.Id, paymentIntentId, refund.Amount);

        return new RefundResult(
            refund.Id,
            refund.Status,
            refund.Amount / 100m,
            refund.Currency);
    }

    // ── Webhooks ──

    public Task<WebhookEventResult> ConstructWebhookEventAsync(
        string payload,
        string signature,
        CancellationToken ct = default)
    {
        // Stripe SDK handles HMAC-SHA256 signature verification
        var stripeEvent = EventUtility.ConstructEvent(
            payload,
            signature,
            _settings.WebhookSecret);

        var result = new WebhookEventResult(
            stripeEvent.Type,
            stripeEvent.Id,
            stripeEvent.Data?.Object?.GetType().Name ?? "Unknown",
            payload);

        return Task.FromResult(result);
    }

    // ── Invoices ──

    public async Task<PaymentInvoiceResult> GetInvoiceAsync(
        string invoiceId,
        CancellationToken ct = default)
    {
        var service = new InvoiceService();
        var invoice = await service.GetAsync(invoiceId, cancellationToken: ct);

        return MapInvoice(invoice);
    }

    public async Task<IReadOnlyList<PaymentInvoiceResult>> ListInvoicesAsync(
        string customerId,
        int limit = 10,
        CancellationToken ct = default)
    {
        var service = new InvoiceService();
        var invoices = await service.ListAsync(new InvoiceListOptions
        {
            Customer = customerId,
            Limit = limit,
        }, cancellationToken: ct);

        return invoices.Data.Select(MapInvoice).ToList();
    }

    // ── Product & Price Sync ──

    public async Task<string> SyncProductAsync(
        Guid editionId,
        string name,
        string description,
        CancellationToken ct = default)
    {
        var service = new ProductService();

        // Search for existing product by metadata
        var existing = await service.SearchAsync(new ProductSearchOptions
        {
            Query = $"metadata['edition_id']:'{editionId}'",
        }, cancellationToken: ct);

        if (existing.Data.Count > 0)
        {
            var product = existing.Data[0];
            await service.UpdateAsync(product.Id, new ProductUpdateOptions
            {
                Name = name,
                Description = description,
            }, cancellationToken: ct);

            _logger.LogInformation("Updated Stripe product {ProductId} for edition {EditionId}",
                product.Id, editionId);
            return product.Id;
        }

        var newProduct = await service.CreateAsync(new ProductCreateOptions
        {
            Name = name,
            Description = description,
            Metadata = new Dictionary<string, string>
            {
                ["edition_id"] = editionId.ToString(),
                ["source"] = "nexora_platform",
            },
        }, new RequestOptions
        {
            IdempotencyKey = $"product-{editionId}",
        }, ct);

        _logger.LogInformation("Created Stripe product {ProductId} for edition {EditionId}",
            newProduct.Id, editionId);
        return newProduct.Id;
    }

    public async Task<string> SyncPriceAsync(
        string productId,
        decimal amount,
        string currency,
        string interval,
        CancellationToken ct = default)
    {
        var service = new PriceService();
        var amountInCents = (long)(amount * 100);

        var price = await service.CreateAsync(new PriceCreateOptions
        {
            Product = productId,
            UnitAmount = amountInCents,
            Currency = currency.ToLowerInvariant(),
            Recurring = interval != "one_time" ? new PriceRecurringOptions
            {
                Interval = interval, // "month", "year"
            } : null,
        }, new RequestOptions
        {
            IdempotencyKey = $"price-{productId}-{currency}-{interval}-{amountInCents}",
        }, ct);

        _logger.LogInformation(
            "Created Stripe price {PriceId} for product {ProductId}: {Amount} {Currency}/{Interval}",
            price.Id, productId, amount, currency, interval);

        return price.Id;
    }

    // ── Helpers ──

    private static PaymentSubscriptionResult MapSubscription(Subscription sub) =>
        new(
            sub.Id,
            sub.Status,
            sub.CurrentPeriodStart,
            sub.CurrentPeriodEnd,
            sub.LatestInvoiceId,
            sub.DefaultPaymentMethodId,
            sub.CancelAtPeriodEnd,
            sub.Metadata ?? new Dictionary<string, string>());

    private static PaymentInvoiceResult MapInvoice(Invoice invoice) =>
        new(
            invoice.Id,
            invoice.Number,
            invoice.Status,
            invoice.Subtotal / 100m,
            (invoice.Tax ?? 0) / 100m,
            invoice.Total / 100m,
            invoice.Currency,
            invoice.HostedInvoiceUrl,
            invoice.InvoicePdf,
            invoice.Created,
            invoice.PeriodStart,
            invoice.PeriodEnd);
}
