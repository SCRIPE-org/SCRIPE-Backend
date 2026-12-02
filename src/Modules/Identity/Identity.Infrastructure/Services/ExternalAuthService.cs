using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Identity.Application.Abstractions;
using Identity.Domain.Enums;
using Identity.Infrastructure.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Identity.Infrastructure.Services;

/// <summary>
/// External OAuth / OIDC authentication service implementation for built-in social providers
/// (Google, Facebook, Apple, Microsoft). All outbound requests use per-request
/// <see cref="HttpRequestMessage"/> instances so the shared <see cref="HttpClient"/> is never mutated.
/// </summary>
public sealed partial class ExternalAuthService : IExternalAuthService
{
    private const string GoogleTokenInfoEndpoint = "https://oauth2.googleapis.com/tokeninfo";
    private const string FacebookDebugTokenEndpoint = "https://graph.facebook.com/debug_token";
    private const string FacebookMeEndpoint = "https://graph.facebook.com/me";

    private readonly HttpClient _httpClient;
    private readonly ExternalAuthSettings _settings;
    private readonly ILogger<ExternalAuthService> _logger;

    /// <summary>
    /// Initializes a new instance of <see cref="ExternalAuthService"/>.
    /// </summary>
    public ExternalAuthService(
        HttpClient httpClient,
        IOptions<ExternalAuthSettings> settings,
        ILogger<ExternalAuthService> logger
    )
    {
        _httpClient = httpClient;
        _settings = settings.Value;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<ExternalUserInfo?> ValidateTokenAsync(
        string provider,
        string token,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(provider) || string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        return provider.Trim().ToLowerInvariant() switch
        {
            "google" => await ValidateGoogleTokenAsync(token, cancellationToken),
            "facebook" => await ValidateFacebookTokenAsync(token, cancellationToken),
            "apple" => await ValidateAppleTokenAsync(token, cancellationToken),
            "microsoft" => await ValidateMicrosoftTokenAsync(token, cancellationToken),
            _ => null,
        };
    }

    private async Task<ExternalUserInfo?> ValidateGoogleTokenAsync(
        string token,
        CancellationToken ct
    )
    {
        var expectedClientId = _settings.Google?.ClientId;
        if (string.IsNullOrWhiteSpace(expectedClientId))
        {
            _logger.LogWarning("Google OAuth ClientId is not configured; rejecting token");
            return null;
        }

        try
        {
            var url = $"{GoogleTokenInfoEndpoint}?id_token={Uri.EscapeDataString(token)}";
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            using var response = await _httpClient.SendAsync(request, ct);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Google token validation failed");
                return null;
            }

            var json = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
            if (json.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var aud = TryGetJsonString(json, "aud");
            if (!string.Equals(aud, expectedClientId, StringComparison.Ordinal))
            {
                _logger.LogWarning("Google token audience mismatch");
                return null;
            }

            var iss = TryGetJsonString(json, "iss");
            if (
                iss is not null
                && !string.Equals(iss, "https://accounts.google.com", StringComparison.Ordinal)
                && !string.Equals(iss, "accounts.google.com", StringComparison.Ordinal)
            )
            {
                _logger.LogWarning("Google token issuer mismatch");
                return null;
            }

            var sub = TryGetJsonString(json, "sub");
            if (string.IsNullOrWhiteSpace(sub))
            {
                _logger.LogWarning("Google token missing subject claim");
                return null;
            }

            var email = TryGetJsonString(json, "email");
            var emailVerified =
                !string.IsNullOrWhiteSpace(email) && IsTrueJsonClaim(json, "email_verified");

            return new ExternalUserInfo(
                ProviderId: sub,
                Provider: AuthProvider.Google,
                Email: email,
                EmailVerified: emailVerified,
                FirstName: TryGetJsonString(json, "given_name"),
                LastName: TryGetJsonString(json, "family_name"),
                ImageUrl: TryGetJsonString(json, "picture")
            );
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Error validating Google token: {Reason}", ex.Message);
            return null;
        }
    }

    private async Task<ExternalUserInfo?> ValidateFacebookTokenAsync(
        string token,
        CancellationToken ct
    )
    {
        var appId = _settings.Facebook?.AppId;
        var appSecret = _settings.Facebook?.AppSecret;
        if (string.IsNullOrWhiteSpace(appId) || string.IsNullOrWhiteSpace(appSecret))
        {
            _logger.LogWarning("Facebook AppId/AppSecret are not configured; rejecting token");
            return null;
        }

        try
        {
            // Step 1: Verify the token was minted for THIS Facebook application via debug_token.
            var appAccessToken = $"{appId}|{appSecret}";
            var debugUrl =
                $"{FacebookDebugTokenEndpoint}?input_token={Uri.EscapeDataString(token)}";
            using var debugRequest = new HttpRequestMessage(HttpMethod.Get, debugUrl);
            debugRequest.Headers.Authorization = new AuthenticationHeaderValue(
                "Bearer",
                appAccessToken
            );
            using var debugResponse = await _httpClient.SendAsync(debugRequest, ct);

            if (!debugResponse.IsSuccessStatusCode)
            {
                _logger.LogWarning("Facebook debug_token verification failed");
                return null;
            }

            var debugJson = await debugResponse.Content.ReadFromJsonAsync<JsonElement>(ct);
            if (
                debugJson.ValueKind != JsonValueKind.Object
                || !debugJson.TryGetProperty("data", out var data)
                || data.ValueKind != JsonValueKind.Object
            )
            {
                _logger.LogWarning("Facebook debug_token response missing data payload");
                return null;
            }

            var isValid =
                data.TryGetProperty("is_valid", out var isValidEl)
                && isValidEl.ValueKind == JsonValueKind.True;
            var tokenAppId = TryGetJsonStringOrNumber(data, "app_id");
            if (!isValid || !string.Equals(tokenAppId, appId, StringComparison.Ordinal))
            {
                _logger.LogWarning("Facebook token is invalid or belongs to another app");
                return null;
            }

            if (
                data.TryGetProperty("expires_at", out var expiresAtEl)
                && expiresAtEl.ValueKind == JsonValueKind.Number
                && expiresAtEl.TryGetInt64(out var expiresAt)
                && expiresAt > 0
                && expiresAt <= DateTimeOffset.UtcNow.ToUnixTimeSeconds()
            )
            {
                _logger.LogWarning("Facebook token has expired");
                return null;
            }

            var debugUserId = TryGetJsonStringOrNumber(data, "user_id");

            // Step 2: Fetch user profile from Facebook Graph /me using the verified token.
            var meUrl = $"{FacebookMeEndpoint}?fields=id,email,first_name,last_name,picture";
            using var meRequest = new HttpRequestMessage(HttpMethod.Get, meUrl);
            meRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var meResponse = await _httpClient.SendAsync(meRequest, ct);

            if (!meResponse.IsSuccessStatusCode)
            {
                _logger.LogWarning("Facebook /me lookup failed");
                return null;
            }

            var json = await meResponse.Content.ReadFromJsonAsync<JsonElement>(ct);
            if (json.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var providerId = TryGetJsonStringOrNumber(json, "id");
            if (string.IsNullOrWhiteSpace(providerId))
            {
                _logger.LogWarning("Facebook profile missing id claim");
                return null;
            }

            if (
                !string.IsNullOrWhiteSpace(debugUserId)
                && !string.Equals(providerId, debugUserId, StringComparison.Ordinal)
            )
            {
                _logger.LogWarning("Facebook /me id does not match debug_token user_id");
                return null;
            }

            string? imageUrl = null;
            if (
                json.TryGetProperty("picture", out var picture)
                && picture.ValueKind == JsonValueKind.Object
                && picture.TryGetProperty("data", out var picData)
                && picData.ValueKind == JsonValueKind.Object
            )
            {
                imageUrl = TryGetJsonString(picData, "url");
            }

            // Facebook Graph does not expose an email verification guarantee; never trust email for auto-linking.
            return new ExternalUserInfo(
                ProviderId: providerId,
                Provider: AuthProvider.Facebook,
                Email: TryGetJsonString(json, "email"),
                EmailVerified: false,
                FirstName: TryGetJsonString(json, "first_name"),
                LastName: TryGetJsonString(json, "last_name"),
                ImageUrl: imageUrl
            );
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Error validating Facebook token: {Reason}", ex.Message);
            return null;
        }
    }

    private static string? TryGetJsonString(JsonElement root, string propertyName) =>
        root.TryGetProperty(propertyName, out var el) && el.ValueKind == JsonValueKind.String
            ? el.GetString()
            : null;

    private static string? TryGetJsonStringOrNumber(JsonElement root, string propertyName)
    {
        if (!root.TryGetProperty(propertyName, out var el))
            return null;

        return el.ValueKind switch
        {
            JsonValueKind.String => el.GetString(),
            JsonValueKind.Number => el.GetRawText(),
            _ => null,
        };
    }

    private static bool IsTrueJsonClaim(JsonElement root, string propertyName) =>
        root.TryGetProperty(propertyName, out var el)
        && (
            el.ValueKind == JsonValueKind.True
            || (
                el.ValueKind == JsonValueKind.String
                && string.Equals(el.GetString(), "true", StringComparison.OrdinalIgnoreCase)
            )
        );
}
