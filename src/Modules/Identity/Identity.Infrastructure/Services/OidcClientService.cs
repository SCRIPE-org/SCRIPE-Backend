using Core.Application.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Implements the OIDC / pure OAuth2 client — initiating SSO login (or Sudo-gated account linking) and handling
/// callbacks by talking directly to the external identity provider.
/// </summary>
/// <remarks>
/// Every security-relevant value (nonce, PKCE verifier, purpose, link target, redirect URI) is stored in a
/// single-use server-side <see cref="ExternalAuthStateTicket"/> (10-minute TTL); the browser only holds the opaque
/// <c>state</c> handle, so none of it can be forged or swapped by the client.
/// </remarks>
public sealed partial class OidcClientService : IOidcClientService
{
    private const string ProtocolOidc = "oidc";
    private const string ProtocolOAuth2 = "oauth2";

    private readonly IIdentityProviderRepository _idpRepository;
    private readonly HttpClient _httpClient;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IExternalAuthStateStore _stateStore;
    private readonly IExternalRedirectUriValidator _redirectUriValidator;
    private readonly ILogger<OidcClientService> _logger;
    private readonly bool _allowPrivateNetworks;

    /// <summary>
    /// Initializes a new instance of the <see cref="OidcClientService"/> class.
    /// </summary>
    public OidcClientService(
        IIdentityProviderRepository idpRepository,
        HttpClient httpClient,
        IIdEncryptionService idEncryption,
        IExternalAuthStateStore stateStore,
        IExternalRedirectUriValidator redirectUriValidator,
        ILogger<OidcClientService> logger,
        IdpConnectionProbeOptions? probeOptions = null
    )
    {
        _idpRepository = idpRepository;
        _httpClient = httpClient;
        _idEncryption = idEncryption;
        _stateStore = stateStore;
        _redirectUriValidator = redirectUriValidator;
        _logger = logger;
        _allowPrivateNetworks = probeOptions?.AllowPrivateNetworks ?? false;
    }

    /// <inheritdoc />
    public async Task<OidcChallengeResult> CreateChallengeAsync(
        Guid identityProviderId,
        string callbackUrl,
        string purpose = ExternalAuthPurposes.Login,
        Guid? linkAdminId = null,
        Guid? linkTenantId = null,
        CancellationToken ct = default
    )
    {
        if (!ExternalAuthPurposes.IsValid(purpose))
            throw new InvalidOperationException("Unsupported SSO purpose");
        if (purpose == ExternalAuthPurposes.Link && linkAdminId is null)
            throw new InvalidOperationException("An account link requires the target admin");
        if (
            purpose == ExternalAuthPurposes.Login
            && (linkAdminId is not null || linkTenantId is not null)
        )
            throw new InvalidOperationException("A login challenge cannot carry a link target");

        var idp = await LoadAndValidateProviderAsync(identityProviderId, ct);
        var protocol = ResolveProtocol(idp);
        var endpoints = await ResolveEndpointsAsync(idp, protocol, ct);

        // A provider that pins its own registered redirect URI is authoritative; otherwise the caller-supplied
        // URI must belong to the platform / tenant origin allow-list (no open redirect, no code exfiltration).
        var redirectUri = idp.RedirectUri;
        if (string.IsNullOrWhiteSpace(redirectUri))
        {
            if (!await _redirectUriValidator.IsAllowedAsync(callbackUrl, ct))
                throw new InvalidOperationException("Redirect URI is not allowed");
            redirectUri = callbackUrl;
        }

        var codeVerifier = GenerateCodeVerifier();
        var nonce = protocol == ProtocolOidc ? GenerateCodeVerifier() : null;

        var state = await _stateStore.CreateAsync(
            new ExternalAuthStateTicket
            {
                Protocol = protocol,
                IdentityProviderId = identityProviderId,
                Purpose = purpose,
                Nonce = nonce,
                CodeVerifier = codeVerifier,
                RedirectUri = redirectUri,
                LinkAdminId = linkAdminId,
                LinkTenantId = linkTenantId,
            },
            ct
        );

        var queryParameters = new Dictionary<string, string?>
        {
            ["client_id"] = idp.ClientId,
            ["response_type"] = "code",
            ["redirect_uri"] = redirectUri,
            ["state"] = state,
            ["code_challenge"] = GenerateCodeChallenge(codeVerifier),
            ["code_challenge_method"] = "S256",
        };

        var scopes = string.IsNullOrWhiteSpace(idp.Scopes)
            ? (protocol == ProtocolOidc ? "openid profile email" : null)
            : idp.Scopes;
        if (scopes is not null)
            queryParameters["scope"] = scopes;
        if (nonce is not null)
            queryParameters["nonce"] = nonce;

        var authUrl = Microsoft.AspNetCore.WebUtilities.QueryHelpers.AddQueryString(
            endpoints.AuthorizationEndpoint,
            queryParameters
        );

        _logger.LogInformation(
            "Created {Protocol} {Purpose} challenge for provider {ProviderId} ({ProviderName})",
            protocol,
            purpose,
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
        string state,
        string callbackUrl,
        CancellationToken ct = default
    )
    {
        var ticket =
            await _stateStore.ConsumeAsync(state, ct)
            ?? throw new InvalidOperationException("SSO state is invalid, expired or already used");

        if (ticket.IdentityProviderId != identityProviderId)
            throw new InvalidOperationException(
                "SSO state does not belong to this identity provider"
            );

        var idp = await LoadAndValidateProviderAsync(identityProviderId, ct);
        var protocol = ResolveProtocol(idp);
        if (!string.Equals(ticket.Protocol, protocol, StringComparison.Ordinal))
            throw new InvalidOperationException("SSO state was issued for a different protocol");

        var redirectUri = string.IsNullOrWhiteSpace(idp.RedirectUri)
            ? callbackUrl
            : idp.RedirectUri;
        if (!string.Equals(redirectUri, ticket.RedirectUri, StringComparison.Ordinal))
            throw new InvalidOperationException(
                "Redirect URI does not match the one used at challenge time"
            );

        var endpoints = await ResolveEndpointsAsync(idp, protocol, ct);
        var tokenResult = await ExchangeAuthorizationCodeAsync(
            idp,
            endpoints,
            authorizationCode,
            redirectUri,
            ticket.CodeVerifier
                ?? throw new InvalidOperationException("SSO state is missing its PKCE verifier"),
            ct
        );

        var claimMapping = ParseClaimMapping(idp.ClaimMappingJson);
        var identity =
            protocol == ProtocolOidc
                ? await ResolveOidcIdentityAsync(
                    idp,
                    endpoints,
                    tokenResult,
                    ticket,
                    claimMapping,
                    ct
                )
                : await ResolveOAuth2IdentityAsync(idp, endpoints, tokenResult, claimMapping, ct);

        _logger.LogInformation(
            "{Protocol} callback successful for provider {ProviderId}, purpose {Purpose}",
            protocol,
            identityProviderId,
            ticket.Purpose
        );

        return new OidcUserInfo
        {
            Subject = identity.Subject,
            Email = identity.Email,
            EmailVerified = identity.EmailVerified,
            MfaSatisfied = identity.MfaSatisfied,
            Name = identity.Name,
            ProviderName = idp.Slug,
            IdentityProviderId = identityProviderId,
            TenantId = idp.TenantId,
            TrustIdpMfa = idp.TrustIdpMfa,
            EnabledForAdmins = idp.EnabledForAdmins,
            EnabledForUsers = idp.EnabledForUsers,
            Purpose = ticket.Purpose,
            LinkAdminId = ticket.LinkAdminId,
            LinkTenantId = ticket.LinkTenantId,
        };
    }

    private async Task<IdentityProvider> LoadAndValidateProviderAsync(
        Guid identityProviderId,
        CancellationToken ct
    )
    {
        var idp =
            await _idpRepository.GetByIdAsync(identityProviderId, ct)
            ?? throw new InvalidOperationException(
                $"Identity provider {identityProviderId} not found"
            );

        if (!idp.IsActive)
            throw new InvalidOperationException("Identity provider is disabled");

        if (string.IsNullOrEmpty(idp.ClientId))
            throw new InvalidOperationException("Identity provider ClientId is not configured");

        return idp;
    }

    private static string ResolveProtocol(IdentityProvider idp)
    {
        if (string.Equals(idp.Protocol, ProtocolOAuth2, StringComparison.OrdinalIgnoreCase))
            return ProtocolOAuth2;
        if (string.Equals(idp.Protocol, ProtocolOidc, StringComparison.OrdinalIgnoreCase))
            return ProtocolOidc;

        throw new InvalidOperationException(
            $"Protocol '{idp.Protocol}' is not handled by the OIDC/OAuth2 client"
        );
    }
}
