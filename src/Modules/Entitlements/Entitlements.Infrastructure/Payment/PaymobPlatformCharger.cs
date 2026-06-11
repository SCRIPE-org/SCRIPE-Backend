
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Entitlements.Application.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Core.Application.Common;

namespace Entitlements.Infrastructure.Payment;

/// <summary>
/// Paymob charge result — abstracted from the raw API response.
/// </summary>
public record PaymobChargeResult(bool Success, string? TransactionId, string? FailureReason);

/// <summary>
/// Platform-level (background job) Paymob charge service.
///
/// Unlike PaymobHttpClient (which is scoped to the current tenant HTTP request),
/// this service authenticates using the platform's own Paymob API key from
/// appsettings.json and is safe to call from background jobs where no
/// ITenantPaymentGatewayContext is available.
///
/// Used by: PaymobRecurringBillingJob.
/// </summary>
public sealed class PaymobPlatformCharger
{
    private readonly HttpClient _http;
    private readonly PaymobSettings _settings;
    private readonly ILogger<PaymobPlatformCharger> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    // Cached platform auth token (process-lifetime; refreshed at expiry)
    private string? _authToken;
    private DateTime _tokenExpiry = DateTime.MinValue;
    private readonly SemaphoreSlim _lock = new(1, 1);

    public PaymobPlatformCharger(
        HttpClient http,
        IOptions<PaymobSettings> settings,
        ILogger<PaymobPlatformCharger> logger)
    {
        _http = http;
        _settings = settings.Value;
        _logger = logger;
        _http.BaseAddress = new Uri(_settings.BaseUrl);
    }

    /// <summary>
    /// Charge a saved card token for recurring billing.
    /// Paymob's "Pay" API re-uses the saved card token from initial registration.
    /// </summary>
    public async Task<PaymobChargeResult> ChargeTokenAsync(
        string cardToken, long amountCents, string currency, CancellationToken ct = default)
    {
        try
        {
            var authToken = await GetAuthTokenAsync(ct);

            // Step 1: Create order
            var order = await PostAsync<JsonElement>("/ecommerce/orders", new
            {
                auth_token = authToken,
                delivery_needed = false,
                amount_cents = amountCents,
                currency,
                items = Array.Empty<object>(),
            }, ct);

            var orderId = order.GetProperty("id").GetInt64();

            // Step 2: Generate payment key
            var integrationId = int.TryParse(_settings.IntegrationId, out var id) ? id : 0;
            var payKey = await PostAsync<JsonElement>("/acceptance/payment_keys", new
            {
                auth_token = authToken,
                amount_cents = amountCents,
                expiration = 3600,
                order_id = orderId,
                currency,
                billing_data = new
                {
                    apartment = "N/A",
                    email = "platform@scripe.org",
                    floor = "N/A",
                    first_name = "Platform",
                    street = "N/A",
                    building = "N/A",
                    phone_number = "N/A",
                    shipping_method = "N/A",
                    postal_code = "N/A",
                    city = "N/A",
                    country = "N/A",
                    last_name = "Commission",
                    state = "N/A",
                },
                integration_id = integrationId,
                lock_order_when_paid = false,
            }, ct);

            var paymentToken = payKey.GetProperty("token").GetString()!;

            // Step 3: Pay with saved token
            var payResult = await PostAsync<JsonElement>("/acceptance/payments/pay", new
            {
                source = new { identifier = cardToken, subtype = "TOKEN" },
                payment_token = paymentToken,
            }, ct);

            var success = payResult.TryGetProperty("success", out var successEl)
                && successEl.GetBoolean();

            var txId = payResult.TryGetProperty("id", out var txEl)
                ? txEl.GetRawText()
                : null;

            var failureReason = payResult.TryGetProperty("data", out var dataEl)
                && dataEl.TryGetProperty("message", out var msgEl)
                ? msgEl.GetString()
                : null;

            return new PaymobChargeResult(success, txId, failureReason);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Paymob token charge failed for currency {Currency}, amount {Amount}",
                currency, amountCents);
            return new PaymobChargeResult(false, null, ex.Message);
        }
    }

    private async Task<T> PostAsync<T>(string endpoint, object body, CancellationToken ct)
    {
        var json = JsonSerializer.Serialize(body, JsonOptions);
        var content = new StringContent(json, Encoding.UTF8, "application/json");
        var response = await _http.PostAsync(endpoint, content, ct);

        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync(ct);
            throw new HttpRequestException(
                $"Paymob {endpoint} failed ({(int)response.StatusCode}): {err}",
                null, response.StatusCode);
        }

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
                Encoding.UTF8, "application/json");

            var response = await _http.PostAsync("/auth/tokens", content, ct);
            var result = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct);
            _authToken = result.GetProperty("token").GetString()!;
            _tokenExpiry = DateTime.UtcNow.AddMinutes(50);
            return _authToken;
        }
        finally
        {
            _lock.Release();
        }
    }
}
