// FILE-EXCEPTION: file length

using System.Text.Json;
using Core.Application.Abstractions.Payment;
using Core.Application.Common;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Entitlements.Infrastructure.Payment;

/// <summary>
/// PayPal implementation of <see cref="IPaymentGateway"/>.
/// Uses PayPal REST API v2 (Orders) and v1 (Subscriptions) via <see cref="PayPalHttpClient"/>.
///
/// Checkout: Creates a PayPal subscription (recurring) or order (one-time) → returns approval URL.
///   — GatewayPriceMapping cache: Product + Plan IDs are cached per EditionPrice in the DB.
///     On subsequent checkouts for the same plan, the cached IDs are reused to avoid hitting
///     the PayPal API unnecessarily (prevents rate-limit exhaustion).
/// Portal: Not supported by PayPal — provides external "Manage on PayPal" link.
/// Webhook: Verified via PayPal's /v1/notifications/verify-webhook-signature endpoint.
/// </summary>
public class PayPalPaymentGateway : IPaymentGateway
{
    private readonly PayPalHttpClient _client;
    private readonly PayPalSettings _settings;
    private readonly IGatewayPriceMappingRepository _priceMapping;
    private readonly IEntitlementsUnitOfWork _uow;
    private readonly ILogger<PayPalPaymentGateway> _logger;

    public string GatewayName => "PayPal";

    public PayPalPaymentGateway(
        PayPalHttpClient client,
        IOptions<PayPalSettings> settings,
        IGatewayPriceMappingRepository priceMapping,
        IEntitlementsUnitOfWork uow,
        ILogger<PayPalPaymentGateway> logger
    )
    {
        _client = client;
        _settings = settings.Value;
        _priceMapping = priceMapping;
        _uow = uow;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<CheckoutSessionResult> CreateCheckoutSessionAsync(
        CheckoutRequest request,
        CancellationToken ct = default
    )
    {
        EnsureEnabled();

        _logger.LogInformation(
            "Creating PayPal checkout for Subscription {SubscriptionId}, Edition {EditionName}",
            request.SubscriptionId,
            request.EditionName
        );

        var isLifetime = request.BillingInterval.Equals(
            "lifetime",
            StringComparison.OrdinalIgnoreCase
        );

        if (isLifetime)
        {
            // One-time payment via PayPal Orders API v2
            return await CreateOneTimeOrderAsync(request, ct);
        }

        // Recurring subscription via PayPal Subscriptions API v1
        return await CreateSubscriptionAsync(request, ct);
    }

    /// <inheritdoc />
    public async Task<PaymentLinkResult> CreatePaymentLinkAsync(
        PaymentLinkRequest request,
        CancellationToken ct = default
    )
    {
        EnsureEnabled();

        _logger.LogInformation(
            "Creating PayPal payment link for Subscription {SubscriptionId}",
            request.SubscriptionId
        );

        // PayPal uses orders for one-time payment links
        var amountDecimal = request.AmountInSmallestUnit / 100m;

        var orderBody = new
        {
            intent = "CAPTURE",
            purchase_units = new[]
            {
                new
                {
                    reference_id = request.SubscriptionId.ToString(),
                    description = request.EditionName,
                    amount = new
                    {
                        currency_code = request.Currency.ToUpperInvariant(),
                        value = amountDecimal.ToString("F2"),
                    },
                },
            },
            payment_source = new
            {
                paypal = new
                {
                    experience_context = new
                    {
                        brand_name = "SCRIPE",
                        landing_page = "LOGIN",
                        user_action = "PAY_NOW",
                        return_url = _settings.SuccessUrl,
                        cancel_url = _settings.CancelUrl,
                    },
                },
            },
        };

        var result = await _client.PostAsync<JsonElement>("/v2/checkout/orders", orderBody, ct);

        var orderId = result.GetProperty("id").GetString() ?? string.Empty;
        var approvalLink =
            GetLinkFromResponse(result, "payer-action")
            ?? GetLinkFromResponse(result, "approve")
            ?? string.Empty;

        _logger.LogInformation("PayPal payment link created: OrderId={OrderId}", orderId);

        return new PaymentLinkResult { Url = approvalLink, LinkId = orderId };
    }

    /// <inheritdoc />
    public Task<PortalSessionResult> CreatePortalSessionAsync(
        string gatewayCustomerId,
        string returnUrl,
        CancellationToken ct = default
    )
    {
        // PayPal doesn't have a hosted billing portal like Stripe.
        // Return a deep-link to PayPal's subscriptions management page.
        var portalUrl = _settings.UseSandbox
            ? "https://www.sandbox.paypal.com/myaccount/autopay/"
            : "https://www.paypal.com/myaccount/autopay/";

        _logger.LogInformation(
            "PayPal portal redirect for Customer {CustomerId} → {PortalUrl}",
            gatewayCustomerId,
            portalUrl
        );

        return Task.FromResult(
            new PortalSessionResult
            {
                Url = portalUrl,
                SessionId = $"paypal-portal-{gatewayCustomerId}",
            }
        );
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
            "Cancelling PayPal subscription {SubscriptionId}, Immediately: {Immediately}",
            gatewaySubscriptionId,
            immediately
        );

        try
        {
            var endpoint = $"/v1/billing/subscriptions/{gatewaySubscriptionId}/cancel";
            await _client.PostAsync(endpoint, new { reason = "Cancelled by platform admin" }, ct);

            _logger.LogInformation(
                "PayPal subscription {SubscriptionId} cancelled",
                gatewaySubscriptionId
            );
            return true;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(
                ex,
                "PayPal subscription cancellation failed for {SubscriptionId}: {Message}",
                gatewaySubscriptionId,
                ex.Message
            );
            return false;
        }
    }

    /// <inheritdoc />
    public async Task<WebhookVerificationResult> VerifyWebhookAsync(
        string payload,
        string signatureHeader,
        CancellationToken ct = default
    )
    {
        EnsureEnabled();

        if (string.IsNullOrWhiteSpace(payload))
            throw new ArgumentException("Webhook payload is required.", nameof(payload));

        try
        {
            // Parse headers from the combined signature header
            // PayPal sends: PAYPAL-TRANSMISSION-ID, PAYPAL-TRANSMISSION-TIME,
            // PAYPAL-CERT-URL, PAYPAL-AUTH-ALGO, PAYPAL-TRANSMISSION-SIG
            var headers = ParsePayPalHeaders(signatureHeader);

            var isValid = await _client.VerifyWebhookSignatureAsync(
                _settings.WebhookId,
                headers.GetValueOrDefault("transmission_id", ""),
                headers.GetValueOrDefault("transmission_time", ""),
                headers.GetValueOrDefault("cert_url", ""),
                headers.GetValueOrDefault("auth_algo", ""),
                headers.GetValueOrDefault("transmission_sig", ""),
                payload,
                ct
            );

            if (!isValid)
            {
                _logger.LogWarning("PayPal webhook verification failed");
                return new WebhookVerificationResult
                {
                    IsValid = false,
                    EventType = string.Empty,
                    EventId = string.Empty,
                    RawJson = payload,
                };
            }

            // Parse the event from the payload
            var payloadDoc = JsonDocument.Parse(payload);
            var root = payloadDoc.RootElement;
            var eventType = root.GetProperty("event_type").GetString() ?? string.Empty;
            var eventId = root.GetProperty("id").GetString() ?? string.Empty;

            // Extract metadata from the resource
            var metadata = new Dictionary<string, string>();
            if (root.TryGetProperty("resource", out var resource))
            {
                // PayPal's legacy sale webhook uses the root id for the notification,
                // resource.id for the sale/refund, and billing_agreement_id for the
                // subscription. Keep those identifiers distinct so payments and refunds
                // can be joined to the same tenant transaction.
                var resourceId = GetStringProperty(resource, "id");
                var billingAgreementId = GetStringProperty(resource, "billing_agreement_id");
                var saleId = GetStringProperty(resource, "sale_id");

                if (!string.IsNullOrWhiteSpace(billingAgreementId))
                    metadata["paypal_subscription_id"] = billingAgreementId;
                else if (eventType.StartsWith("BILLING.SUBSCRIPTION.", StringComparison.Ordinal))
                    metadata["paypal_subscription_id"] = resourceId;

                if (eventType == "PAYMENT.SALE.COMPLETED")
                    metadata["paypal_sale_id"] = resourceId;
                else if (eventType == "PAYMENT.SALE.REFUNDED")
                {
                    metadata["paypal_refund_id"] = resourceId;
                    metadata["paypal_sale_id"] = saleId;
                }

                // Subscriber info
                if (resource.TryGetProperty("subscriber", out var subscriber))
                {
                    if (subscriber.TryGetProperty("payer_id", out var payerId))
                        metadata["paypal_payer_id"] = payerId.GetString() ?? string.Empty;
                    if (subscriber.TryGetProperty("email_address", out var email))
                        metadata["paypal_email"] = email.GetString() ?? string.Empty;
                }

                // Custom ID (our subscription ID)
                if (resource.TryGetProperty("custom_id", out var customId))
                    metadata[$"{_settings.MetadataPrefix}_user_sub_id"] =
                        customId.GetString() ?? string.Empty;

                // Plan ID
                if (resource.TryGetProperty("plan_id", out var planId))
                    metadata["paypal_plan_id"] = planId.GetString() ?? string.Empty;

                // Status
                if (resource.TryGetProperty("status", out var status))
                    metadata["paypal_status"] = status.GetString() ?? string.Empty;

                // Amount (from billing_info or purchase_units)
                if (
                    resource.TryGetProperty("billing_info", out var billingInfo)
                    && billingInfo.TryGetProperty("last_payment", out var lastPayment)
                    && lastPayment.TryGetProperty("amount", out var amount)
                )
                {
                    if (amount.TryGetProperty("value", out var value))
                        metadata["amount"] = value.GetString() ?? string.Empty;
                    if (amount.TryGetProperty("currency_code", out var currCode))
                        metadata["currency"] = currCode.GetString() ?? string.Empty;
                }

                // Legacy PAYMENT.SALE events use amount.total/currency.
                if (resource.TryGetProperty("amount", out var legacyAmount))
                {
                    if (legacyAmount.TryGetProperty("total", out var total))
                        metadata["amount"] = total.GetString() ?? string.Empty;
                    if (legacyAmount.TryGetProperty("currency", out var currency))
                        metadata["currency"] = currency.GetString() ?? string.Empty;
                }
            }

            _logger.LogInformation(
                "PayPal webhook verified: EventType={EventType}, EventId={EventId}",
                eventType,
                eventId
            );

            return new WebhookVerificationResult
            {
                IsValid = true,
                EventType = eventType,
                EventId = eventId,
                RawJson = payload,
                Metadata = metadata,
            };
        }
        catch (Exception ex) when (ex is not ArgumentException)
        {
            _logger.LogWarning(ex, "PayPal webhook verification error: {Message}", ex.Message);
            return new WebhookVerificationResult
            {
                IsValid = false,
                EventType = string.Empty,
                EventId = string.Empty,
                RawJson = payload,
            };
        }
    }

    private static string GetStringProperty(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? string.Empty
            : string.Empty;

    /// <inheritdoc />
    public Task<CreateCustomerResult> CreateCustomerAsync(
        string email,
        string name,
        Dictionary<string, string>? metadata = null,
        CancellationToken ct = default
    )
    {
        // PayPal auto-creates payer accounts from email.
        // No explicit customer creation API needed.
        _logger.LogInformation("PayPal customer payer reference mapped");

        return Task.FromResult(
            new CreateCustomerResult
            {
                CustomerId = email, // PayPal uses email as the customer identifier
            }
        );
    }

    // ── Private Helpers ──

    private async Task<CheckoutSessionResult> CreateSubscriptionAsync(
        CheckoutRequest request,
        CancellationToken ct
    )
    {
        var interval = request.BillingInterval.ToUpperInvariant() switch
        {
            "MONTH" or "MONTHLY" => "MONTH",
            "YEAR" or "YEARLY" => "YEAR",
            "WEEK" or "WEEKLY" => "WEEK",
            "DAY" or "DAILY" => "DAY",
            _ => "MONTH",
        };

        var amountDecimal = request.AmountInSmallestUnit / 100m;

        // ── GatewayPriceMapping Cache ──────────────────────────────────
        // Check if we already have a cached PayPal Plan ID for this
        // EditionPrice. If so, reuse it — no API calls needed.
        // This prevents rate-limit exhaustion in production where many
        // tenants may subscribe to the same edition simultaneously.
        string planId;
        bool isCachedPlan = false;

        GatewayPriceMapping? cached = null;
        if (request.EditionPriceId != Guid.Empty)
        {
            cached = await _priceMapping.GetActiveAsync(
                request.EditionPriceId,
                PaymentGatewayType.PayPal,
                ct
            );
        }

        if (cached is not null && !string.IsNullOrWhiteSpace(cached.GatewayPlanId))
        {
            planId = cached.GatewayPlanId;
            isCachedPlan = true;
            _logger.LogInformation(
                "PayPal: Reusing cached Plan {PlanId} for EditionPrice {EditionPriceId}",
                planId,
                request.EditionPriceId
            );
        }
        else
        {
            // Step 1: Create a product (once per edition name)
            var productBody = new
            {
                name = request.EditionName,
                description = $"{request.EditionName} Subscription",
                type = "SERVICE",
                category = "SOFTWARE",
            };
            var product = await _client.PostAsync<JsonElement>(
                "/v1/catalogs/products",
                productBody,
                ct
            );
            var productId = product.GetProperty("id").GetString()!;

            // Step 2: Create a billing plan
            var planBody = new
            {
                product_id = productId,
                name = $"{request.EditionName} — {interval}LY Plan",
                billing_cycles = new[]
                {
                    new
                    {
                        frequency = new { interval_unit = interval, interval_count = 1 },
                        tenure_type = "REGULAR",
                        sequence = 1,
                        total_cycles = 0, // Infinite
                        pricing_scheme = new
                        {
                            fixed_price = new
                            {
                                value = amountDecimal.ToString("F2"),
                                currency_code = request.Currency.ToUpperInvariant(),
                            },
                        },
                    },
                },
                payment_preferences = new
                {
                    auto_bill_outstanding = true,
                    payment_failure_threshold = 3,
                },
            };
            var plan = await _client.PostAsync<JsonElement>("/v1/billing/plans", planBody, ct);
            planId = plan.GetProperty("id").GetString()!;

            // Step 3: Persist the mapping so future checkouts reuse these IDs
            if (request.EditionPriceId != Guid.Empty)
            {
                var mapping = new GatewayPriceMapping
                {
                    Id = Guid.NewGuid(),
                    EditionPriceId = request.EditionPriceId,
                    Gateway = PaymentGatewayType.PayPal,
                    GatewayPlanId = planId,
                    GatewayProductId = productId,
                    IsActive = true,
                    LastVerifiedAt = DateTime.UtcNow,
                };
                await _priceMapping.AddAsync(mapping, ct);
                await _uow.SaveChangesAsync(ct);

                _logger.LogInformation(
                    "PayPal: Cached Product {ProductId} / Plan {PlanId} for EditionPrice {EditionPriceId}",
                    productId,
                    planId,
                    request.EditionPriceId
                );
            }
        }

        // Step 4: Create a subscription with the plan (always a new subscription per checkout)
        var subBody = new
        {
            plan_id = planId,
            custom_id = request.SubscriptionId.ToString(),
            application_context = new
            {
                brand_name = "SCRIPE",
                locale = "en-US",
                user_action = "SUBSCRIBE_NOW",
                return_url = !string.IsNullOrEmpty(request.SuccessUrl)
                    ? request.SuccessUrl
                    : _settings.SuccessUrl,
                cancel_url = !string.IsNullOrEmpty(request.CancelUrl)
                    ? request.CancelUrl
                    : _settings.CancelUrl,
            },
        };
        var subscription = await _client.PostAsync<JsonElement>(
            "/v1/billing/subscriptions",
            subBody,
            ct
        );
        var subId = subscription.GetProperty("id").GetString() ?? string.Empty;
        var approvalLink = GetLinkFromResponse(subscription, "approve") ?? string.Empty;

        _logger.LogInformation(
            "PayPal subscription created: {SubId} for Subscription {SubscriptionId} (cachedPlan: {IsCached})",
            subId,
            request.SubscriptionId,
            isCachedPlan
        );

        return new CheckoutSessionResult
        {
            SessionId = subId,
            Url = approvalLink,
            GatewayCustomerId = null, // Set after approval webhook
        };
    }

    private async Task<CheckoutSessionResult> CreateOneTimeOrderAsync(
        CheckoutRequest request,
        CancellationToken ct
    )
    {
        var amountDecimal = request.AmountInSmallestUnit / 100m;

        var orderBody = new
        {
            intent = "CAPTURE",
            purchase_units = new[]
            {
                new
                {
                    reference_id = request.SubscriptionId.ToString(),
                    description = $"{request.EditionName} (Lifetime)",
                    custom_id = request.SubscriptionId.ToString(),
                    amount = new
                    {
                        currency_code = request.Currency.ToUpperInvariant(),
                        value = amountDecimal.ToString("F2"),
                    },
                },
            },
            payment_source = new
            {
                paypal = new
                {
                    experience_context = new
                    {
                        brand_name = "SCRIPE",
                        landing_page = "LOGIN",
                        user_action = "PAY_NOW",
                        return_url = !string.IsNullOrEmpty(request.SuccessUrl)
                            ? request.SuccessUrl
                            : _settings.SuccessUrl,
                        cancel_url = !string.IsNullOrEmpty(request.CancelUrl)
                            ? request.CancelUrl
                            : _settings.CancelUrl,
                    },
                },
            },
        };

        var result = await _client.PostAsync<JsonElement>("/v2/checkout/orders", orderBody, ct);

        var orderId = result.GetProperty("id").GetString() ?? string.Empty;
        var approvalLink =
            GetLinkFromResponse(result, "payer-action")
            ?? GetLinkFromResponse(result, "approve")
            ?? string.Empty;

        _logger.LogInformation(
            "PayPal one-time order created: {OrderId} for Subscription {SubscriptionId}",
            orderId,
            request.SubscriptionId
        );

        return new CheckoutSessionResult
        {
            SessionId = orderId,
            Url = approvalLink,
            GatewayCustomerId = null,
        };
    }

    private static string? GetLinkFromResponse(JsonElement response, string rel)
    {
        if (response.TryGetProperty("links", out var links))
        {
            foreach (var link in links.EnumerateArray())
            {
                if (
                    link.TryGetProperty("rel", out var linkRel)
                    && linkRel.GetString()?.Equals(rel, StringComparison.OrdinalIgnoreCase) == true
                    && link.TryGetProperty("href", out var href)
                )
                {
                    return href.GetString();
                }
            }
        }
        return null;
    }

    /// <summary>
    /// Parse PayPal webhook headers from a serialized header string.
    /// In practice, these come from individual HTTP headers.
    /// </summary>
    private static Dictionary<string, string> ParsePayPalHeaders(string headerData)
    {
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            // Try JSON parse first (controller may serialize headers as JSON)
            var doc = JsonDocument.Parse(headerData);
            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                headers[prop.Name] = prop.Value.GetString() ?? string.Empty;
            }
        }
        catch
        {
            // Fallback: semicolon-delimited key=value pairs
            foreach (var pair in headerData.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = pair.Split('=', 2);
                if (parts.Length == 2)
                    headers[parts[0].Trim()] = parts[1].Trim();
            }
        }
        return headers;
    }

    /// <inheritdoc />
    public async Task<bool> VerifyConnectionAsync(CancellationToken ct = default)
    {
        EnsureEnabled();

        try
        {
            // Perform a minimal request to verify credentials
            // PayPal's /v1/catalogs/products with limit=1 is lightweight and requires auth
            await _client.GetAsync<JsonElement>("/v1/catalogs/products?page_size=1", ct);
            return true;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "PayPal connection verification failed: {Message}", ex.Message);
            return false;
        }
    }

    private void EnsureEnabled()
    {
        if (!_settings.Enabled)
        {
            throw new InvalidOperationException(
                "PayPal payment gateway is not enabled. Set 'PayPal:Enabled' to true in appsettings.json "
                    + "and provide valid API credentials."
            );
        }

        if (
            string.IsNullOrWhiteSpace(_settings.ClientId)
            || string.IsNullOrWhiteSpace(_settings.ClientSecret)
        )
        {
            throw new InvalidOperationException(
                "PayPal ClientId/ClientSecret are not configured. Set 'PayPal:ClientId' and 'PayPal:ClientSecret' in appsettings.json."
            );
        }
    }
}
