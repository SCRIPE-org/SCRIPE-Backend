// FILE-EXCEPTION: file length
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Entitlements.Application.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Entitlements.Infrastructure.Payment;

/// <summary>
/// Defines utility methods and parameters for the Paymob Charge Outcome component within the identity, billing, or system layers.
/// </summary>
public enum PaymobChargeOutcome
{
    Succeeded = 1,
    Declined = 2,
    Unknown = 3,
}

/// <summary>
/// Defines utility methods and parameters for the Paymob Order State component within the identity, billing, or system layers.
/// </summary>
public enum PaymobOrderState
{
    Open = 0,
    Pending = 1,
    Succeeded = 2,
    Failed = 3,
    Mismatch = 4,
    Unknown = 5,
}

/// <summary>
/// Defines utility methods and parameters for the Paymob Charge Result component within the identity, billing, or system layers.
/// </summary>
public sealed record PaymobChargeResult(
    PaymobChargeOutcome Outcome,
    string? TransactionId,
    string? FailureReason
)
{
    public bool Success => Outcome == PaymobChargeOutcome.Succeeded;
}

/// <summary>
/// Defines utility methods and parameters for the Paymob Order Status component within the identity, billing, or system layers.
/// </summary>
public sealed record PaymobOrderStatus(
    PaymobOrderState State,
    string? TransactionId,
    string? FailureReason
);

/// <summary>
/// Interface detailing the abstract methods and method signatures for handling paymob recurring charge client actions.
/// </summary>
public interface IPaymobRecurringChargeClient
{
    Task<long> CreateOrderAsync(
        long amountInSmallestUnit,
        string currency,
        string merchantOrderId,
        CancellationToken ct = default
    );

    Task<string> CreatePaymentKeyAsync(
        long orderId,
        long amountInSmallestUnit,
        string currency,
        CancellationToken ct = default
    );

    Task<PaymobChargeResult> ChargeTokenAsync(
        string cardToken,
        string paymentToken,
        CancellationToken ct = default
    );

    Task<PaymobOrderStatus> GetOrderStatusAsync(
        long orderId,
        long expectedAmountInSmallestUnit,
        string expectedCurrency,
        CancellationToken ct = default
    );
}

/// <summary>
/// Platform Paymob client used by recurring billing jobs. Charge execution is split into
/// order creation, durable local persistence, and token charge so a process crash cannot
/// cause an automatic second charge with unknown gateway outcome.
/// </summary>
public sealed class PaymobPlatformCharger : IPaymobRecurringChargeClient
{
    private readonly HttpClient _http;
    private readonly PaymobSettings _settings;
    private readonly ILogger<PaymobPlatformCharger> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private string? _authToken;
    private DateTime _tokenExpiry = DateTime.MinValue;
    private readonly SemaphoreSlim _lock = new(1, 1);

    public PaymobPlatformCharger(
        HttpClient http,
        IOptions<PaymobSettings> settings,
        ILogger<PaymobPlatformCharger> logger
    )
    {
        _http = http;
        _settings = settings.Value;
        _logger = logger;
        _http.BaseAddress = new Uri(_settings.BaseUrl);
    }

    public async Task<long> CreateOrderAsync(
        long amountInSmallestUnit,
        string currency,
        string merchantOrderId,
        CancellationToken ct = default
    )
    {
        var authToken = await GetAuthTokenAsync(ct);
        var order = await PostAsync<JsonElement>(
            "/ecommerce/orders",
            new
            {
                auth_token = authToken,
                delivery_needed = false,
                amount_cents = amountInSmallestUnit,
                currency,
                merchant_order_id = merchantOrderId,
                items = Array.Empty<object>(),
            },
            ct
        );

        if (
            !order.TryGetProperty("id", out var idElement)
            || !idElement.TryGetInt64(out var orderId)
        )
            throw new InvalidOperationException(
                "Paymob order response did not contain a valid order id."
            );

        return orderId;
    }

    public async Task<string> CreatePaymentKeyAsync(
        long orderId,
        long amountInSmallestUnit,
        string currency,
        CancellationToken ct = default
    )
    {
        var integrationId = int.TryParse(_settings.IntegrationId, out var id) ? id : 0;
        if (integrationId <= 0)
            throw new InvalidOperationException("Paymob integration id is not configured.");

        var authToken = await GetAuthTokenAsync(ct);
        var payKey = await PostAsync<JsonElement>(
            "/acceptance/payment_keys",
            new
            {
                auth_token = authToken,
                amount_cents = amountInSmallestUnit,
                expiration = 3600,
                order_id = orderId,
                currency,
                billing_data = new
                {
                    apartment = "N/A",
                    email = "billing@scripe.org",
                    floor = "N/A",
                    first_name = "SCRIPE",
                    street = "N/A",
                    building = "N/A",
                    phone_number = "N/A",
                    shipping_method = "N/A",
                    postal_code = "N/A",
                    city = "N/A",
                    country = "N/A",
                    last_name = "Billing",
                    state = "N/A",
                },
                integration_id = integrationId,
                lock_order_when_paid = true,
            },
            ct
        );

        if (
            !payKey.TryGetProperty("token", out var tokenElement)
            || string.IsNullOrWhiteSpace(tokenElement.GetString())
        )
        {
            throw new InvalidOperationException(
                "Paymob payment-key response did not contain a token."
            );
        }

        return tokenElement.GetString()!;
    }

    public async Task<PaymobChargeResult> ChargeTokenAsync(
        string cardToken,
        long amountInSmallestUnit,
        string currency,
        CancellationToken ct = default
    )
    {
        var merchantOrderId = $"scripe-platform-charge-{Guid.NewGuid():N}";
        var orderId = await CreateOrderAsync(amountInSmallestUnit, currency, merchantOrderId, ct);
        var paymentToken = await CreatePaymentKeyAsync(orderId, amountInSmallestUnit, currency, ct);
        return await ChargeTokenAsync(cardToken, paymentToken, ct);
    }

    public async Task<PaymobChargeResult> ChargeTokenAsync(
        string cardToken,
        string paymentToken,
        CancellationToken ct = default
    )
    {
        try
        {
            var response = await PostAsync<JsonElement>(
                "/acceptance/payments/pay",
                new
                {
                    source = new { identifier = cardToken, subtype = "TOKEN" },
                    payment_token = paymentToken,
                },
                ct
            );

            var transactionId = GetJsonString(response, "id");
            var success = IsTrue(response, "success") && !IsTrue(response, "pending");
            if (success)
                return new(PaymobChargeOutcome.Succeeded, transactionId, null);

            if (IsTrue(response, "pending"))
                return new(
                    PaymobChargeOutcome.Unknown,
                    transactionId,
                    "Paymob charge remains pending."
                );

            return new(
                PaymobChargeOutcome.Declined,
                transactionId,
                SanitizeFailure(GetNestedMessage(response))
            );
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return new(
                PaymobChargeOutcome.Unknown,
                null,
                "Paymob charge timed out; reconciliation required."
            );
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Paymob token charge returned an uncertain transport outcome");
            return new(
                PaymobChargeOutcome.Unknown,
                null,
                "Paymob charge response unavailable; reconciliation required."
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Paymob token charge returned an uncertain outcome");
            return new(
                PaymobChargeOutcome.Unknown,
                null,
                "Paymob charge outcome unknown; reconciliation required."
            );
        }
    }

    public async Task<PaymobOrderStatus> GetOrderStatusAsync(
        long orderId,
        long expectedAmountInSmallestUnit,
        string expectedCurrency,
        CancellationToken ct = default
    )
    {
        try
        {
            await GetAuthTokenAsync(ct);
            var response = await _http.GetAsync($"/ecommerce/orders/{orderId}", ct);
            await EnsureSuccessAsync(response, "/ecommerce/orders/{orderId}", ct);
            var order = await response.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, ct);

            var orderAmount = TryGetInt64(order, "amount_cents");
            var orderCurrency = GetJsonString(order, "currency");
            if (
                orderAmount != expectedAmountInSmallestUnit
                || !string.Equals(
                    orderCurrency,
                    expectedCurrency,
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                return new(
                    PaymobOrderState.Mismatch,
                    null,
                    "Paymob order amount or currency mismatch."
                );
            }

            if (
                !order.TryGetProperty("transactions", out var transactions)
                || transactions.ValueKind != JsonValueKind.Array
            )
            {
                return new(PaymobOrderState.Open, null, null);
            }

            JsonElement? failed = null;
            foreach (var transaction in transactions.EnumerateArray())
            {
                var txAmount = TryGetInt64(transaction, "amount_cents");
                var txCurrency = GetJsonString(transaction, "currency") ?? orderCurrency;
                if (
                    txAmount != expectedAmountInSmallestUnit
                    || !string.Equals(
                        txCurrency,
                        expectedCurrency,
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                {
                    continue;
                }

                var txId = GetJsonString(transaction, "id");
                if (IsTrue(transaction, "success") && !IsTrue(transaction, "pending"))
                    return new(PaymobOrderState.Succeeded, txId, null);

                if (IsTrue(transaction, "pending"))
                    return new(PaymobOrderState.Pending, txId, null);

                failed = transaction;
            }

            return failed.HasValue
                ? new(
                    PaymobOrderState.Failed,
                    GetJsonString(failed.Value, "id"),
                    SanitizeFailure(GetNestedMessage(failed.Value))
                )
                : new(PaymobOrderState.Open, null, null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to reconcile Paymob order {OrderId}", orderId);
            return new(PaymobOrderState.Unknown, null, "Paymob order status unavailable.");
        }
    }

    private async Task<T> PostAsync<T>(string endpoint, object body, CancellationToken ct)
    {
        var content = new StringContent(
            JsonSerializer.Serialize(body, JsonOptions),
            Encoding.UTF8,
            "application/json"
        );
        var response = await _http.PostAsync(endpoint, content, ct);
        await EnsureSuccessAsync(response, endpoint, ct);
        return (await response.Content.ReadFromJsonAsync<T>(JsonOptions, ct))!;
    }

    private async Task<string> GetAuthTokenAsync(CancellationToken ct)
    {
        if (_authToken is not null && DateTime.UtcNow < _tokenExpiry)
            return _authToken;

        await _lock.WaitAsync(ct);
        try
        {
            if (_authToken is not null && DateTime.UtcNow < _tokenExpiry)
                return _authToken;

            var content = new StringContent(
                JsonSerializer.Serialize(new { api_key = _settings.ApiKey }),
                Encoding.UTF8,
                "application/json"
            );
            var response = await _http.PostAsync("/auth/tokens", content, ct);
            await EnsureSuccessAsync(response, "/auth/tokens", ct);
            var result = await response.Content.ReadFromJsonAsync<JsonElement>(
                cancellationToken: ct
            );
            _authToken = result.GetProperty("token").GetString();
            if (string.IsNullOrWhiteSpace(_authToken))
                throw new InvalidOperationException(
                    "Paymob authentication response did not contain a token."
                );

            _tokenExpiry = DateTime.UtcNow.AddMinutes(50);
            _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
                "Bearer",
                _authToken
            );
            return _authToken;
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task EnsureSuccessAsync(
        HttpResponseMessage response,
        string endpoint,
        CancellationToken ct
    )
    {
        if (response.IsSuccessStatusCode)
            return;

        _ = await response.Content.ReadAsStringAsync(ct);
        _logger.LogError(
            "Paymob API error: {StatusCode} {Endpoint}",
            (int)response.StatusCode,
            endpoint
        );
        throw new HttpRequestException(
            $"Paymob request failed with HTTP {(int)response.StatusCode}.",
            null,
            response.StatusCode
        );
    }

    private static bool IsTrue(JsonElement value, string property) =>
        value.TryGetProperty(property, out var element)
        && (
            element.ValueKind == JsonValueKind.True
            || (
                element.ValueKind == JsonValueKind.String
                && bool.TryParse(element.GetString(), out var parsed)
                && parsed
            )
        );

    private static long? TryGetInt64(JsonElement value, string property)
    {
        if (!value.TryGetProperty(property, out var element))
            return null;
        if (element.ValueKind == JsonValueKind.Number && element.TryGetInt64(out var number))
            return number;
        return
            element.ValueKind == JsonValueKind.String
            && long.TryParse(element.GetString(), out number)
            ? number
            : null;
    }

    private static string? GetJsonString(JsonElement value, string property)
    {
        if (!value.TryGetProperty(property, out var element))
            return null;
        return element.ValueKind == JsonValueKind.String
            ? element.GetString()
            : element.GetRawText().Trim('"');
    }

    private static string? GetNestedMessage(JsonElement value) =>
        value.TryGetProperty("data", out var data)
        && data.TryGetProperty("message", out var message)
            ? message.GetString()
            : null;

    private static string SanitizeFailure(string? reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            return "Payment declined by Paymob.";
        var sanitized = reason.Replace("\r", " ").Replace("\n", " ").Trim();
        return sanitized.Length <= 1000 ? sanitized : sanitized[..1000];
    }
}
