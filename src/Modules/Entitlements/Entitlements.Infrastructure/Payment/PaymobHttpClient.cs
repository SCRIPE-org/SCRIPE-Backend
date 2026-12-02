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
/// Typed HTTP client for Paymob Accept API.
/// Handles session-based authentication token acquisition and caching.
/// </summary>
public class PaymobHttpClient
{
    private readonly HttpClient _http;
    private readonly PaymobSettings _settings;
    private readonly ITenantPaymentGatewayContext _tenantContext;
    private readonly ILogger<PaymobHttpClient> _logger;

    private string? _authToken;
    private DateTime _tokenExpiry = DateTime.MinValue;
    private readonly SemaphoreSlim _tokenLock = new(1, 1);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public PaymobHttpClient(
        HttpClient http,
        IOptions<PaymobSettings> settings,
        ITenantPaymentGatewayContext tenantContext,
        ILogger<PaymobHttpClient> logger
    )
    {
        _http = http;
        _settings = settings.Value;
        _tenantContext = tenantContext;
        _logger = logger;
        _http.BaseAddress = new Uri(_settings.BaseUrl);
    }

    /// <summary>Send an authenticated POST request with JSON body.</summary>
    public async Task<T?> PostAsync<T>(string endpoint, object body, CancellationToken ct = default)
    {
        await EnsureAuthenticatedAsync(ct);
        var json = JsonSerializer.Serialize(body, JsonOptions);
        var content = new StringContent(json, Encoding.UTF8, "application/json");
        var response = await _http.PostAsync(endpoint, content, ct);
        await EnsureSuccessAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<T>(JsonOptions, ct);
    }

    /// <summary>Send an authenticated GET request and parse JSON response.</summary>
    public async Task<T?> GetAsync<T>(string endpoint, CancellationToken ct = default)
    {
        await EnsureAuthenticatedAsync(ct);
        var response = await _http.GetAsync(endpoint, ct);
        await EnsureSuccessAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<T>(JsonOptions, ct);
    }

    /// <summary>Send a POST request with explicit auth token in body.</summary>
    public async Task<T?> PostWithTokenAsync<T>(
        string endpoint,
        object body,
        CancellationToken ct = default
    )
    {
        var token = await GetAuthTokenAsync(ct);

        // Merge auth_token into the body
        var bodyJson = JsonSerializer.SerializeToElement(body, JsonOptions);
        var dict =
            JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(bodyJson.GetRawText())
            ?? new();
        dict["auth_token"] = JsonSerializer.SerializeToElement(token);

        var content = new StringContent(
            JsonSerializer.Serialize(dict),
            Encoding.UTF8,
            "application/json"
        );
        var response = await _http.PostAsync(endpoint, content, ct);
        await EnsureSuccessAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<T>(JsonOptions, ct);
    }

    /// <summary>Get the current auth token (acquiring if needed).</summary>
    public async Task<string> GetAuthTokenAsync(CancellationToken ct = default)
    {
        await EnsureAuthenticatedAsync(ct);
        return _authToken!;
    }

    /// <summary>
    /// Authenticate with Paymob's /auth/tokens endpoint.
    /// </summary>
    private async Task EnsureAuthenticatedAsync(CancellationToken ct)
    {
        if (_authToken is not null && DateTime.UtcNow < _tokenExpiry)
            return;

        await _tokenLock.WaitAsync(ct);
        try
        {
            if (_authToken is not null && DateTime.UtcNow < _tokenExpiry)
                return;

            _logger.LogDebug("Acquiring Paymob auth token");

            var apiKey = GetApiKey();
            var authBody = new { api_key = apiKey };
            var content = new StringContent(
                JsonSerializer.Serialize(authBody),
                Encoding.UTF8,
                "application/json"
            );

            var response = await _http.PostAsync("/auth/tokens", content, ct);
            await EnsureSuccessAsync(response, ct);

            var result = await response.Content.ReadFromJsonAsync<JsonElement>(
                cancellationToken: ct
            );
            _authToken = result.GetProperty("token").GetString();

            // Paymob tokens are valid for ~1 hour, refresh at 50 minutes
            _tokenExpiry = DateTime.UtcNow.AddMinutes(50);

            _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
                "Bearer",
                _authToken
            );

            _logger.LogDebug("Paymob auth token acquired");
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
            _logger.LogError(
                "Paymob API error: {StatusCode} {Endpoint}",
                (int)response.StatusCode,
                response.RequestMessage?.RequestUri
            );
            throw new HttpRequestException(
                $"Paymob API returned {(int)response.StatusCode}: {response.ReasonPhrase}",
                null,
                response.StatusCode
            );
        }
    }

    private string GetApiKey() =>
        _tenantContext.HasOverride && _tenantContext.GatewayType == PaymentGatewayType.Paymob
            ? _tenantContext.ClientId // For Paymob, ClientId stores the API Key
            : _settings.ApiKey;

    public string GetHmac()
    {
        if (!_tenantContext.HasOverride || _tenantContext.GatewayType != PaymentGatewayType.Paymob)
        {
            return _settings.HmacSecret;
        }

        return !string.IsNullOrWhiteSpace(_tenantContext.WebhookId)
            ? _tenantContext.WebhookId
            : _tenantContext.SecretKey;
    }
}
