using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Core.Application.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Implements OIDC Client operations — initiating SSO login and handling callbacks
/// by communicating directly with external identity providers.
/// </summary>
public sealed partial class OidcClientService : IOidcClientService
{
    private readonly IIdentityProviderRepository _idpRepository;
    private readonly HttpClient _httpClient;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILogger<OidcClientService> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="OidcClientService"/> class.
    /// </summary>
    public OidcClientService(
        IIdentityProviderRepository idpRepository,
        HttpClient httpClient,
        IIdEncryptionService idEncryption,
        ILogger<OidcClientService> logger
    )
    {
        _idpRepository = idpRepository;
        _httpClient = httpClient;
        _idEncryption = idEncryption;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<OidcChallengeResult> CreateChallengeAsync(
        Guid identityProviderId,
        string callbackUrl,
        CancellationToken ct = default
    )
    {
        var idp = await LoadAndValidateProviderAsync(identityProviderId, ct);
        var oidcConfig = await DiscoverOidcConfigurationAsync(idp.Authority!, ct);

        var codeVerifier = GenerateCodeVerifier();
        var codeChallenge = GenerateCodeChallenge(codeVerifier);
        var state = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

        var queryParameters = new Dictionary<string, string?>
        {
            ["client_id"] = idp.ClientId,
            ["response_type"] = "code",
            ["scope"] = idp.Scopes ?? "openid profile email",
            ["redirect_uri"] = idp.RedirectUri ?? callbackUrl,
            ["state"] = state,
            ["code_challenge"] = codeChallenge,
            ["code_challenge_method"] = "S256",
        };

        var authUrl = Microsoft.AspNetCore.WebUtilities.QueryHelpers.AddQueryString(
            oidcConfig.AuthorizationEndpoint,
            queryParameters
        );

        _logger.LogInformation(
            "Created OIDC challenge for provider {ProviderId} ({ProviderName})",
            identityProviderId,
            idp.Name
        );

        return new OidcChallengeResult
        {
            AuthorizationUrl = authUrl,
            CodeVerifier = codeVerifier,
            State = state,
        };
    }

    /// <inheritdoc />
    public async Task<OidcUserInfo> HandleCallbackAsync(
        Guid identityProviderId,
        string authorizationCode,
        string codeVerifier,
        string callbackUrl,
        CancellationToken ct = default
    )
    {
        var idp = await LoadAndValidateProviderAsync(identityProviderId, ct);
        var oidcConfig = await DiscoverOidcConfigurationAsync(idp.Authority!, ct);

        var tokenRequest = new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = authorizationCode,
            ["redirect_uri"] = idp.RedirectUri ?? callbackUrl,
            ["client_id"] = idp.ClientId!,
            ["code_verifier"] = codeVerifier,
        };

        if (!string.IsNullOrEmpty(idp.ClientSecretEncrypted))
        {
            try
            {
                tokenRequest["client_secret"] = _idEncryption.DecryptString(idp.ClientSecretEncrypted);
            }
            catch (Exception ex) when (ex is CryptographicException or FormatException)
            {
                throw new InvalidOperationException(
                    "Identity provider client secret could not be decrypted (stale or corrupted configuration)"
                );
            }
        }

        var tokenResponse = await _httpClient.PostAsync(
            oidcConfig.TokenEndpoint,
            new FormUrlEncodedContent(tokenRequest),
            ct
        );

        if (!tokenResponse.IsSuccessStatusCode)
        {
            var error = await tokenResponse.Content.ReadAsStringAsync(ct);
            _logger.LogError(
                "OIDC token exchange failed for provider {ProviderId}: {Error}",
                identityProviderId,
                error
            );
            throw new InvalidOperationException($"Token exchange failed: {error}");
        }

        var tokenResult = await tokenResponse.Content.ReadFromJsonAsync<JsonElement>(ct);
        var idToken = tokenResult.GetProperty("id_token").GetString();
        _ = tokenResult.GetProperty("access_token").GetString();

        if (string.IsNullOrEmpty(idToken))
            throw new InvalidOperationException("Token endpoint response did not include an id_token");

        var claims = await ValidateAndDecodeIdTokenClaimsAsync(idToken, idp, oidcConfig, ct);
        var claimMapping = ParseClaimMapping(idp.ClaimMappingJson);

        var subject =
            GetClaimValue(claims, claimMapping, "sub")
            ?? throw new InvalidOperationException("ID token missing 'sub' claim");

        _logger.LogInformation(
            "OIDC callback successful for provider {ProviderId}, subject: {Subject}",
            identityProviderId,
            subject
        );

        return new OidcUserInfo
        {
            Subject = subject,
            Email = GetClaimValue(claims, claimMapping, "email"),
            Name = GetClaimValue(claims, claimMapping, "name") ?? GetClaimValue(claims, claimMapping, "preferred_username"),
            ProviderName = idp.Slug,
            IdentityProviderId = identityProviderId,
            TenantId = idp.TenantId,
        };
    }

    private async Task<IdentityProvider> LoadAndValidateProviderAsync(
        Guid identityProviderId,
        CancellationToken ct
    )
    {
        var idp =
            await _idpRepository.GetByIdAsync(identityProviderId, ct)
            ?? throw new InvalidOperationException($"Identity provider {identityProviderId} not found");

        if (string.IsNullOrEmpty(idp.Authority))
            throw new InvalidOperationException("Identity provider Authority URL is not configured");

        if (string.IsNullOrEmpty(idp.ClientId))
            throw new InvalidOperationException("Identity provider ClientId is not configured");

        return idp;
    }
}
