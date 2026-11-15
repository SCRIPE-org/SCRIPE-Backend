using System.Net.Http.Json;
using System.Text.Json;
using Identity.Application.Abstractions;
using Identity.Domain.Enums;
using Identity.Infrastructure.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Identity.Infrastructure.Services;

/// <summary>
/// External OAuth authentication service implementation.
/// </summary>
public sealed class ExternalAuthService : IExternalAuthService
{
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
        return provider.ToLowerInvariant() switch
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
        try
        {
            var url = $"https://oauth2.googleapis.com/tokeninfo?id_token={token}";
            var response = await _httpClient.GetAsync(url, ct);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Google token validation failed");
                return null;
            }

            var json = await response.Content.ReadFromJsonAsync<JsonElement>(ct);

            // Verify audience matches our client ID
            var aud = json.GetProperty("aud").GetString();
            if (aud != _settings.Google?.ClientId)
            {
                _logger.LogWarning("Google token audience mismatch");
                return null;
            }

            return new ExternalUserInfo(
                ProviderId: json.GetProperty("sub").GetString() ?? "",
                Provider: AuthProvider.Google,
                Email: json.TryGetProperty("email", out var email) ? email.GetString() : null,
                EmailVerified: json.TryGetProperty("email_verified", out var ev)
                    && (ev.ValueKind == JsonValueKind.True || ev.GetString() == "true"),
                FirstName: json.TryGetProperty("given_name", out var fn) ? fn.GetString() : null,
                LastName: json.TryGetProperty("family_name", out var ln) ? ln.GetString() : null,
                ImageUrl: json.TryGetProperty("picture", out var pic) ? pic.GetString() : null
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
        try
        {
            var url =
                $"https://graph.facebook.com/me?fields=id,email,first_name,last_name,picture&access_token={token}";
            var response = await _httpClient.GetAsync(url, ct);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Facebook token validation failed");
                return null;
            }

            var json = await response.Content.ReadFromJsonAsync<JsonElement>(ct);

            string? imageUrl = null;
            if (
                json.TryGetProperty("picture", out var picture)
                && picture.TryGetProperty("data", out var data)
                && data.TryGetProperty("url", out var url2)
            )
            {
                imageUrl = url2.GetString();
            }

            return new ExternalUserInfo(
                ProviderId: json.GetProperty("id").GetString() ?? "",
                Provider: AuthProvider.Facebook,
                Email: json.TryGetProperty("email", out var email) ? email.GetString() : null,
                EmailVerified: true, // Facebook emails are verified
                FirstName: json.TryGetProperty("first_name", out var fn) ? fn.GetString() : null,
                LastName: json.TryGetProperty("last_name", out var ln) ? ln.GetString() : null,
                ImageUrl: imageUrl
            );
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Error validating Facebook token: {Reason}", ex.Message);
            return null;
        }
    }

    private async Task<ExternalUserInfo?> ValidateAppleTokenAsync(
        string token,
        CancellationToken ct
    )
    {
        // Apple uses JWT ID tokens - validate signature and claims
        try
        {
            // For Apple, the token is a JWT that needs to be validated
            // This is a simplified implementation - production should validate signature
            var parts = token.Split('.');
            if (parts.Length != 3)
            {
                return null;
            }

            var payload = parts[1];
            var paddedPayload = payload.PadRight(
                payload.Length + (4 - payload.Length % 4) % 4,
                '='
            );
            var jsonBytes = Convert.FromBase64String(
                paddedPayload.Replace('-', '+').Replace('_', '/')
            );
            var json = JsonSerializer.Deserialize<JsonElement>(jsonBytes);

            return new ExternalUserInfo(
                ProviderId: json.GetProperty("sub").GetString() ?? "",
                Provider: AuthProvider.Apple,
                Email: json.TryGetProperty("email", out var email) ? email.GetString() : null,
                EmailVerified: json.TryGetProperty("email_verified", out var ev)
                    && (ev.ValueKind == JsonValueKind.True || ev.GetString() == "true"),
                FirstName: null, // Apple doesn't always provide name
                LastName: null,
                ImageUrl: null
            );
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Error validating Apple token: {Reason}", ex.Message);
            return null;
        }
    }

    private async Task<ExternalUserInfo?> ValidateMicrosoftTokenAsync(
        string token,
        CancellationToken ct
    )
    {
        try
        {
            var url = "https://graph.microsoft.com/v1.0/me";
            _httpClient.DefaultRequestHeaders.Authorization =
                new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

            var response = await _httpClient.GetAsync(url, ct);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Microsoft token validation failed");
                return null;
            }

            var json = await response.Content.ReadFromJsonAsync<JsonElement>(ct);

            return new ExternalUserInfo(
                ProviderId: json.GetProperty("id").GetString() ?? "",
                Provider: AuthProvider.Microsoft,
                Email: json.TryGetProperty("mail", out var mail) ? mail.GetString()
                    : json.TryGetProperty("userPrincipalName", out var upn) ? upn.GetString()
                    : null,
                EmailVerified: true,
                FirstName: json.TryGetProperty("givenName", out var fn) ? fn.GetString() : null,
                LastName: json.TryGetProperty("surname", out var ln) ? ln.GetString() : null,
                ImageUrl: null
            );
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Error validating Microsoft token: {Reason}", ex.Message);
            return null;
        }
    }
}
