// FILE-EXCEPTION: file length

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Core.Application.Abstractions.Payment;
using Core.Application.Helpers;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Entitlements.Infrastructure.Payment;

/// <summary>
/// Paymob (MENA region) implementation of <see cref="IPaymentGateway"/>.
/// Uses Paymob's Accept API for payment processing and HMAC-SHA512 for webhook verification.
///
/// Recurring billing: Paymob uses tokenization. First payment captures a card token;
/// subsequent charges use the token via /acceptance/payments/pay.
/// Subscription lifecycle is managed by our background jobs, not Paymob.
///
/// Supported regions: Egypt, Saudi Arabia, UAE, Pakistan, Oman.
/// </summary>
public class PaymobPaymentGateway : IPaymentGateway
{
    private readonly PaymobHttpClient _client;
    private readonly PaymobSettings _settings;
    private readonly ILogger<PaymobPaymentGateway> _logger;

    public string GatewayName => "Paymob";

    public PaymobPaymentGateway(
        PaymobHttpClient client,
        IOptions<PaymobSettings> settings,
        ILogger<PaymobPaymentGateway> logger
    )
    {
        _client = client;
        _settings = settings.Value;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<CheckoutSessionResult> CreateCheckoutSessionAsync(
        CheckoutRequest request,
        CancellationToken ct = default
    )
    {
        EnsureEnabled();
        ValidateCurrency(request.Currency);

        _logger.LogInformation(
            "Creating Paymob checkout for Subscription {SubscriptionId}, Edition {EditionName}, Currency {Currency}",
            request.SubscriptionId,
            request.EditionName,
            request.Currency
        );

        // Step 1: Create an order
        var orderBody = new
        {
            amount_cents = request.AmountInSmallestUnit,
            currency = request.Currency.ToUpperInvariant(),
            merchant_order_id = request.SubscriptionId.ToString(),
            items = new[]
            {
                new
                {
                    name = request.EditionName,
                    amount_cents = request.AmountInSmallestUnit,
                    description = $"{request.EditionName} Subscription",
                    quantity = 1,
                },
            },
        };

        var order = await _client.PostWithTokenAsync<JsonElement>(
            "/ecommerce/orders",
            orderBody,
            ct
        );
        var orderId = order.GetProperty("id").GetInt64();

        // Step 2: Create a payment key
        var paymentKeyBody = new
        {
            amount_cents = request.AmountInSmallestUnit,
            expiration = 3600, // 1 hour
            order_id = orderId,
            billing_data = new
            {
                email = request.CustomerEmail ?? "customer@example.com",
                first_name = "Tenant",
                last_name = "Customer",
                phone_number = "+0000000000",
                apartment = "NA",
                floor = "NA",
                street = "NA",
                building = "NA",
                shipping_method = "NA",
                postal_code = "NA",
                city = "NA",
                country = "NA",
                state = "NA",
            },
            currency = request.Currency.ToUpperInvariant(),
            integration_id = int.Parse(_settings.IntegrationId),
            lock_order_when_paid = true,
            redirection_url = string.IsNullOrWhiteSpace(request.SuccessUrl)
                ? null
                : request.SuccessUrl,
            extra = request.Metadata.Count == 0 ? null : request.Metadata,
        };

        var paymentKey = await _client.PostWithTokenAsync<JsonElement>(
            "/acceptance/payment_keys",
            paymentKeyBody,
            ct
        );
        var token = paymentKey.GetProperty("token").GetString()!;

        // Step 3: Build iframe URL
        var iframeUrl =
            $"https://accept.paymob.com/api/acceptance/iframes/{_settings.IframeId}?payment_token={token}";

        _logger.LogInformation(
            "Paymob checkout created: OrderId={OrderId} for Subscription {SubscriptionId}",
            orderId,
            request.SubscriptionId
        );

        return new CheckoutSessionResult
        {
            SessionId = orderId.ToString(),
            Url = iframeUrl,
            GatewayCustomerId = null, // Set after webhook callback
        };
    }

    /// <inheritdoc />
    public async Task<PaymentLinkResult> CreatePaymentLinkAsync(
        PaymentLinkRequest request,
        CancellationToken ct = default
    )
    {
        EnsureEnabled();
        ValidateCurrency(request.Currency);

        _logger.LogInformation(
            "Creating Paymob payment link for Subscription {SubscriptionId}",
            request.SubscriptionId
        );

        // Paymob doesn't have reusable payment links.
        // Create a payment intention and return the checkout URL.
        var result = await CreateCheckoutSessionAsync(
            new CheckoutRequest
            {
                SubscriptionId = request.SubscriptionId,
                TenantId = Guid.Empty,
                EditionId = Guid.Empty,
                EditionName = request.EditionName,
                AmountInSmallestUnit = request.AmountInSmallestUnit,
                Currency = request.Currency,
                BillingInterval = request.IsOneTime ? "lifetime" : request.BillingInterval,
                Metadata = new Dictionary<string, string>(request.Metadata),
            },
            ct
        );

        return new PaymentLinkResult { Url = result.Url, LinkId = result.SessionId };
    }

    /// <inheritdoc />
    public Task<PortalSessionResult> CreatePortalSessionAsync(
        string gatewayCustomerId,
        string returnUrl,
        CancellationToken ct = default
    )
    {
        // Paymob doesn't have a customer portal.
        // Return a link to the Paymob dashboard for merchant self-service.
        _logger.LogInformation(
            "Paymob does not support customer portal. Customer {CustomerId}",
            gatewayCustomerId
        );

        return Task.FromResult(
            new PortalSessionResult
            {
                Url = "https://accept.paymob.com/portal2/en/transactions",
                SessionId = $"paymob-portal-{gatewayCustomerId}",
            }
        );
    }

    /// <inheritdoc />
    public Task<bool> CancelSubscriptionAsync(
        string gatewaySubscriptionId,
        bool immediately = false,
        CancellationToken ct = default
    )
    {
        // Paymob doesn't manage subscriptions — our platform does via background jobs.
        // Cancellation is handled by our SubscriptionReconciliationJob.
        _logger.LogInformation(
            "Paymob subscription cancellation handled internally for {SubscriptionId}",
            gatewaySubscriptionId
        );

        return Task.FromResult(true);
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

        if (
            signatureHeader.Length != 128
            || signatureHeader.Any(character => !Uri.IsHexDigit(character))
        )
        {
            return Task.FromResult(
                new WebhookVerificationResult
                {
                    IsValid = false,
                    EventType = string.Empty,
                    EventId = string.Empty,
                }
            );
        }

        try
        {
            // Paymob webhook verification: HMAC-SHA512 of concatenated fields
            var payloadDoc = JsonDocument.Parse(payload);
            var root = payloadDoc.RootElement;
            var obj = root.GetProperty("obj");

            // Build the HMAC string from specific fields in order
            var hmacFields = new[]
            {
                GetJsonValueAsString(obj, "amount_cents"),
                GetJsonValueAsString(obj, "created_at"),
                GetJsonValueAsString(obj, "currency"),
                GetJsonValueAsString(obj, "error_occured"),
                GetJsonValueAsString(obj, "has_parent_transaction"),
                GetJsonValueAsString(obj, "id"),
                GetJsonValueAsString(obj, "integration_id"),
                GetJsonValueAsString(obj, "is_3d_secure"),
                GetJsonValueAsString(obj, "is_auth"),
                GetJsonValueAsString(obj, "is_capture"),
                GetJsonValueAsString(obj, "is_refunded"),
                GetJsonValueAsString(obj, "is_standalone_payment"),
                GetJsonValueAsString(obj, "is_voided"),
                GetJsonValueAsString(obj, "order", "id"),
                GetJsonValueAsString(obj, "owner"),
                GetJsonValueAsString(obj, "pending"),
                GetJsonValueAsString(obj, "source_data", "pan"),
                GetJsonValueAsString(obj, "source_data", "sub_type"),
                GetJsonValueAsString(obj, "source_data", "type"),
                GetJsonValueAsString(obj, "success"),
            };

            var concatenated = string.Join("", hmacFields);
            var hmacSecret = _client.GetHmac();
            var computedHash = ComputeHmacSha512Bytes(concatenated, hmacSecret);
            var signatureBytes = Convert.FromHexString(signatureHeader);

            if (!CryptographicOperations.FixedTimeEquals(computedHash, signatureBytes))
            {
                _logger.LogWarning("Paymob webhook HMAC verification failed");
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

            // Parse event details
            var eventType = root.TryGetProperty("type", out var typeEl)
                ? typeEl.GetString() ?? "TRANSACTION"
                : "TRANSACTION";
            var transactionId = GetJsonValueAsString(obj, "id");
            var isSuccess = GetJsonValueAsString(obj, "success") == "true";

            // Map Paymob status to our event type
            var mappedEventType = MapPaymobEventType(eventType, isSuccess, obj);

            var metadata = new Dictionary<string, string>
            {
                ["paymob_transaction_id"] = transactionId,
                ["paymob_order_id"] = GetJsonValueAsString(obj, "order", "id"),
                ["paymob_success"] = isSuccess.ToString().ToLowerInvariant(),
                ["amount_cents"] = GetJsonValueAsString(obj, "amount_cents"),
                ["currency"] = GetJsonValueAsString(obj, "currency"),
            };

            // Extract merchant_order_id (our subscription ID)
            if (
                obj.TryGetProperty("order", out var order)
                && order.TryGetProperty("merchant_order_id", out var merchantOrderId)
            )
            {
                metadata["merchant_order_id"] = merchantOrderId.GetString() ?? string.Empty;
            }

            // Extract saved card token for recurring billing
            if (obj.TryGetProperty("token", out var tokenEl))
            {
                var cardToken = tokenEl.GetString();
                if (!string.IsNullOrEmpty(cardToken))
                    metadata["paymob_card_token"] = cardToken;
            }

            _logger.LogInformation(
                "Paymob webhook verified: EventType={EventType}, TransactionId={TransactionId}, Success={Success}",
                mappedEventType,
                transactionId,
                isSuccess
            );

            return Task.FromResult(
                new WebhookVerificationResult
                {
                    IsValid = true,
                    EventType = mappedEventType,
                    EventId = transactionId,
                    RawJson = payload,
                    Metadata = metadata,
                }
            );
        }
        catch (Exception ex) when (ex is not ArgumentException)
        {
            _logger.LogWarning(ex, "Paymob webhook verification error: {Message}", ex.Message);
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
    public Task<CreateCustomerResult> CreateCustomerAsync(
        string email,
        string name,
        Dictionary<string, string>? metadata = null,
        CancellationToken ct = default
    )
    {
        // Paymob doesn't have a customer management API.
        // Customer identity is tracked by email/phone in billing_data.
        _logger.LogInformation("Paymob customer billing reference mapped");

        return Task.FromResult(
            new CreateCustomerResult
            {
                CustomerId = email, // Use email as identifier
            }
        );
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
            var escapedSessionId = Uri.EscapeDataString(sessionId);
            var order = await _client.GetAsync<JsonElement>(
                $"/ecommerce/orders/{escapedSessionId}",
                ct
            );
            if (order.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
                return null;

            var orderId = GetJsonValueAsString(order, "id");
            if (string.IsNullOrWhiteSpace(orderId))
                orderId = sessionId;

            var currency = FirstNonEmpty(
                GetJsonValueAsString(order, "currency"),
                GetJsonValueAsString(order, "order_currency")
            );
            var amountCents = FirstLong(
                GetJsonInt64(order, "amount_cents"),
                GetJsonInt64(order, "total_amount_cents"),
                GetJsonInt64(order, "paid_amount_cents")
            );
            var amountTotal =
                amountCents.HasValue && !string.IsNullOrWhiteSpace(currency)
                    ? CurrencyHelper.FromSmallestUnit(amountCents.Value, currency)
                    : (decimal?)null;
            var metadata = ExtractMetadata(order);
            var merchantOrderId = GetJsonValueAsString(order, "merchant_order_id");
            if (!string.IsNullOrWhiteSpace(merchantOrderId))
                metadata["merchant_order_id"] = merchantOrderId;

            metadata["payment_gateway"] = GatewayName;
            metadata["paymob_order_id"] = orderId;

            var successTransaction = FindSuccessfulTransaction(order, amountCents, currency);
            var gatewayTransactionId = successTransaction.HasValue
                ? GetJsonValueAsString(successTransaction.Value, "id")
                : string.Empty;
            if (!string.IsNullOrWhiteSpace(gatewayTransactionId))
                metadata["paymob_transaction_id"] = gatewayTransactionId;

            var cardToken = successTransaction.HasValue
                ? GetJsonValueAsString(successTransaction.Value, "token")
                : string.Empty;
            if (!string.IsNullOrWhiteSpace(cardToken))
                metadata["paymob_card_token"] = cardToken;

            var paid = IsPaidOrder(order, amountCents, successTransaction);
            var expired = IsExpiredOrder(order);

            return new GatewayCheckoutSessionInfo
            {
                SessionId = orderId,
                Status =
                    paid ? "complete"
                    : expired ? "expired"
                    : "open",
                PaymentStatus = paid ? "paid" : "unpaid",
                Url = GetJsonValueAsString(order, "order_url"),
                GatewaySubscriptionId = orderId,
                GatewayCustomerId = cardToken,
                GatewayPaymentIntentId = gatewayTransactionId,
                Mode = "payment",
                Currency = currency,
                AmountTotal = amountTotal,
                Metadata = metadata,
            };
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(
                ex,
                "Paymob checkout session read-back failed for {SessionId}: {Message}",
                sessionId,
                ex.Message
            );
            return null;
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(
                ex,
                "Paymob checkout session read-back parsing failed for {SessionId}: {Message}",
                sessionId,
                ex.Message
            );
            return null;
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(
                ex,
                "Paymob checkout session read-back returned invalid JSON for {SessionId}: {Message}",
                sessionId,
                ex.Message
            );
            return null;
        }
    }

    // ── Private Helpers ──

    private static string MapPaymobEventType(string paymobType, bool isSuccess, JsonElement obj)
    {
        var isRefunded = GetJsonValueAsString(obj, "is_refunded") == "true";
        var isVoided = GetJsonValueAsString(obj, "is_voided") == "true";

        if (isRefunded)
            return "paymob.transaction.refunded";
        if (isVoided)
            return "paymob.transaction.voided";
        if (isSuccess)
            return "paymob.transaction.success";
        return "paymob.transaction.failed";
    }

    private static string GetJsonValueAsString(JsonElement element, params string[] path)
    {
        var current = element;
        foreach (var key in path)
        {
            if (!current.TryGetProperty(key, out current))
                return string.Empty;
        }

        return current.ValueKind switch
        {
            JsonValueKind.String => current.GetString() ?? string.Empty,
            JsonValueKind.Number => current.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => current.GetRawText(),
        };
    }

    private static long? GetJsonInt64(JsonElement element, params string[] path)
    {
        var value = GetJsonValueAsString(element, path);
        return long.TryParse(value, out var parsed) ? parsed : null;
    }

    private static long? FirstLong(params long?[] values) =>
        values.FirstOrDefault(value => value.HasValue);

    private static string FirstNonEmpty(params string[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)) ?? string.Empty;

    private static Dictionary<string, string> ExtractMetadata(JsonElement order)
    {
        var metadata = new Dictionary<string, string>(StringComparer.Ordinal);
        if (
            !order.TryGetProperty("extra", out var extra)
            || extra.ValueKind != JsonValueKind.Object
        )
            return metadata;

        foreach (var property in extra.EnumerateObject())
        {
            metadata[property.Name] = property.Value.ValueKind switch
            {
                JsonValueKind.String => property.Value.GetString() ?? string.Empty,
                JsonValueKind.Number => property.Value.GetRawText(),
                JsonValueKind.True => "true",
                JsonValueKind.False => "false",
                _ => property.Value.GetRawText(),
            };
        }

        return metadata;
    }

    private static JsonElement? FindSuccessfulTransaction(
        JsonElement order,
        long? expectedAmountInSmallestUnit,
        string expectedCurrency
    )
    {
        if (
            !expectedAmountInSmallestUnit.HasValue
            || expectedAmountInSmallestUnit.Value <= 0
            || string.IsNullOrWhiteSpace(expectedCurrency)
            || !order.TryGetProperty("transactions", out var transactions)
            || transactions.ValueKind != JsonValueKind.Array
        )
        {
            return null;
        }

        foreach (var transaction in transactions.EnumerateArray())
        {
            if (!IsTruthy(transaction, "success") || IsTruthy(transaction, "pending"))
                continue;

            var transactionAmount = GetJsonInt64(transaction, "amount_cents");
            var transactionCurrency = GetJsonValueAsString(transaction, "currency");
            if (
                transactionAmount.HasValue
                && transactionAmount.Value >= expectedAmountInSmallestUnit.Value
                && transactionCurrency.Equals(expectedCurrency, StringComparison.OrdinalIgnoreCase)
            )
            {
                return transaction;
            }
        }

        return null;
    }

    private static bool IsPaidOrder(
        JsonElement order,
        long? amountCents,
        JsonElement? successTransaction
    )
    {
        if (!amountCents.HasValue || amountCents.Value <= 0)
            return false;

        if (successTransaction.HasValue)
            return true;

        var status = FirstNonEmpty(
            GetJsonValueAsString(order, "payment_status"),
            GetJsonValueAsString(order, "status"),
            GetJsonValueAsString(order, "state")
        );
        if (
            status.Equals("paid", StringComparison.OrdinalIgnoreCase)
            || status.Equals("complete", StringComparison.OrdinalIgnoreCase)
            || status.Equals("completed", StringComparison.OrdinalIgnoreCase)
        )
        {
            return true;
        }

        if (IsTruthy(order, "paid") || IsTruthy(order, "is_paid"))
            return true;

        var paidAmount = FirstLong(
            GetJsonInt64(order, "paid_amount_cents"),
            GetJsonInt64(order, "collected_amount_cents")
        );
        return paidAmount.HasValue && paidAmount.Value >= amountCents.Value;
    }

    private static bool IsExpiredOrder(JsonElement order)
    {
        if (IsTruthy(order, "is_expired") || IsTruthy(order, "expired"))
            return true;

        var status = FirstNonEmpty(
            GetJsonValueAsString(order, "payment_status"),
            GetJsonValueAsString(order, "status"),
            GetJsonValueAsString(order, "state")
        );
        return status.Equals("expired", StringComparison.OrdinalIgnoreCase)
            || status.Equals("cancelled", StringComparison.OrdinalIgnoreCase)
            || status.Equals("canceled", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsTruthy(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var value))
            return false;

        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.String => value.GetString() is { } text
                && (
                    text.Equals("true", StringComparison.OrdinalIgnoreCase)
                    || text.Equals("1", StringComparison.OrdinalIgnoreCase)
                    || text.Equals("yes", StringComparison.OrdinalIgnoreCase)
                ),
            JsonValueKind.Number => value.TryGetInt64(out var number) && number != 0,
            _ => false,
        };
    }

    private static byte[] ComputeHmacSha512Bytes(string data, string secret)
    {
        using var hmac = new HMACSHA512(Encoding.UTF8.GetBytes(secret));
        return hmac.ComputeHash(Encoding.UTF8.GetBytes(data));
    }

    /// <inheritdoc />
    public async Task<bool> VerifyConnectionAsync(CancellationToken ct = default)
    {
        EnsureEnabled();

        try
        {
            // Merely attempting to get an auth token validates the API key
            await _client.GetAuthTokenAsync(ct);
            return true;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Paymob connection verification failed: {Message}", ex.Message);
            return false;
        }
    }

    private void ValidateCurrency(string currency)
    {
        if (!_settings.IsCurrencySupported(currency))
        {
            throw new InvalidOperationException(
                $"Currency '{currency}' is not supported by Paymob. "
                    + $"Supported currencies: {string.Join(", ", _settings.SupportedCurrencies)}"
            );
        }
    }

    private void EnsureEnabled()
    {
        if (!_settings.Enabled)
        {
            throw new InvalidOperationException(
                "Paymob payment gateway is not enabled. Set 'Paymob:Enabled' to true in appsettings.json "
                    + "and provide valid API credentials."
            );
        }

        if (string.IsNullOrWhiteSpace(_settings.ApiKey))
        {
            throw new InvalidOperationException(
                "Paymob ApiKey is not configured. Set 'Paymob:ApiKey' in appsettings.json."
            );
        }
    }
}
