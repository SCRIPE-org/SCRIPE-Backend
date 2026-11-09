using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Core.Application.Common;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Entitlements.Infrastructure.Payment;

/// <summary>
/// Typed HTTP client for PayPal REST API.
/// Handles OAuth2 token acquisition, caching, and automatic renewal.
/// </summary>
public class PayPalHttpClient
{
    private readonly HttpClient _http;
    private readonly PayPalSettings _settings;
    private readonly ITenantPaymentGatewayContext _tenantContext;
    private readonly ILogger<PayPalHttpClient> _logger;

    private string? _accessToken;
    private DateTime _tokenExpiry = DateTime.MinValue;
    private readonly SemaphoreSlim _tokenLock = new(1, 1);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public PayPalHttpClient(
        HttpClient http,
        IOptions<PayPalSettings> settings,
        ITenantPaymentGatewayContext tenantContext,
        ILogger<PayPalHttpClient> logger
    )
    {
        _http = http;
        _settings = settings.Value;
        _tenantContext = tenantContext;
        _logger = logger;
        _http.BaseAddress = new Uri(_settings.BaseUrl);
    }

    /// <summary>Send an authenticated GET request.</summary>
    public async Task<T?> GetAsync<T>(string endpoint, CancellationToken ct = default)
    {
        await EnsureAuthenticatedAsync(ct);
        var response = await _http.GetAsync(endpoint, ct);
        await EnsureSuccessAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<T>(JsonOptions, ct);
    }

    /// <summary>Send an authenticated POST request with JSON body.</summary>
    public async Task<T?> PostAsync<T>(string endpoint, object body, CancellationToken ct = default)
    {
        await EnsureAuthenticatedAsync(ct);
        var content = new StringContent(
            JsonSerializer.Serialize(body, JsonOptions),
            Encoding.UTF8,
            "application/json"
        );
        var response = await _http.PostAsync(endpoint, content, ct);
        await EnsureSuccessAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<T>(JsonOptions, ct);
    }

    /// <summary>Send an authenticated POST request without response body.</summary>
    public async Task PostAsync(
        string endpoint,
        object? body = null,
        CancellationToken ct = default
    )
    {
        await EnsureAuthenticatedAsync(ct);
        var content = body is not null
            ? new StringContent(
                JsonSerializer.Serialize(body, JsonOptions),
                Encoding.UTF8,
                "application/json"
            )
            : null;
        var response = await _http.PostAsync(endpoint, content, ct);
        await EnsureSuccessAsync(response, ct);
    }

    /// <summary>
    /// Verify a webhook signature by calling PayPal's verification endpoint.
    /// </summary>
    public async Task<bool> VerifyWebhookSignatureAsync(
        string webhookId,
        string transmissionId,
        string transmissionTime,
        string certUrl,
        string authAlgo,
        string transmissionSig,
        string webhookEvent,
        CancellationToken ct = default
    )
    {
        await EnsureAuthenticatedAsync(ct);

        var verificationBody = new
        {
            auth_algo = authAlgo,
            cert_url = certUrl,
            transmission_id = transmissionId,
            transmission_sig = transmissionSig,
            transmission_time = transmissionTime,
            webhook_id = GetWebhookId(),
            webhook_event = JsonSerializer.Deserialize<JsonElement>(webhookEvent),
        };

        var content = new StringContent(
            JsonSerializer.Serialize(verificationBody),
            Encoding.UTF8,
            "application/json"
        );
        var response = await _http.PostAsync(
            "/v1/notifications/verify-webhook-signature",
            content,
            ct
        );
        await EnsureSuccessAsync(response, ct);

        var result = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct);
        return result.TryGetProperty("verification_status", out var status)
            && status.GetString()?.Equals("SUCCESS", StringComparison.OrdinalIgnoreCase) == true;
    }

    /// <summary>
    /// Acquire or refresh the OAuth2 access token.
    /// Uses client credentials grant with Basic auth.
    /// </summary>
    private async Task EnsureAuthenticatedAsync(CancellationToken ct)
    {
        if (_accessToken is not null && DateTime.UtcNow < _tokenExpiry)
            return;

        await _tokenLock.WaitAsync(ct);
        try
        {
            // Double-check after acquiring lock
            if (_accessToken is not null && DateTime.UtcNow < _tokenExpiry)
                return;

            _logger.LogDebug("Acquiring PayPal OAuth2 access token");

            var clientId = GetClientId();
            var clientSecret = GetClientSecret();

            var credentials = Convert.ToBase64String(
                Encoding.UTF8.GetBytes($"{clientId}:{clientSecret}")
            );

            var request = new HttpRequestMessage(HttpMethod.Post, "/v1/oauth2/token");
            request.Headers.Authorization = new AuthenticationHeaderValue("Basic", credentials);
            request.Content = new FormUrlEncodedContent(
                new[] { new KeyValuePair<string, string>("grant_type", "client_credentials") }
            );

            var response = await _http.SendAsync(request, ct);
            await EnsureSuccessAsync(response, ct);

            var tokenResult = await response.Content.ReadFromJsonAsync<JsonElement>(
                cancellationToken: ct
            );
            _accessToken = tokenResult.GetProperty("access_token").GetString();
            var expiresIn = tokenResult.GetProperty("expires_in").GetInt32();

            // Renew 60s before expiry for safety margin
            _tokenExpiry = DateTime.UtcNow.AddSeconds(expiresIn - 60);

            _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
                "Bearer",
                _accessToken
            );

            _logger.LogDebug("PayPal access token acquired, expires in {ExpiresIn}s", expiresIn);
        }
        finally
        {
            _tokenLock.Release();
        }
    }

    private async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken ct)
    {
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            _logger.LogError(
                "PayPal API error: {StatusCode} {Endpoint} — {Body}",
                (int)response.StatusCode,
                response.RequestMessage?.RequestUri,
                body
            );
            throw new HttpRequestException(
                $"PayPal API returned {(int)response.StatusCode}: {body}",
                null,
                response.StatusCode
            );
        }
    }

    private string GetClientId() =>
        _tenantContext.HasOverride && _tenantContext.GatewayType == PaymentGatewayType.PayPal
            ? _tenantContext.ClientId
            : _settings.ClientId;

    private string GetClientSecret() =>
        _tenantContext.HasOverride && _tenantContext.GatewayType == PaymentGatewayType.PayPal
            ? _tenantContext.SecretKey
            : _settings.ClientSecret;

    private string GetWebhookId() =>
        _tenantContext.HasOverride && _tenantContext.GatewayType == PaymentGatewayType.PayPal
            ? _tenantContext.WebhookId
            : _settings.WebhookId;
}
