using Core.Application.Abstractions;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity;
using Identity.Application.Abstractions;
using Identity.Application.Options;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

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
    private readonly IOptions<CentralFederationOptions>? _federationOptions;
    private readonly ITenantUrlResolver? _tenantUrlResolver;
    private readonly IConfiguration? _configuration;
    private readonly ITenantRepository? _tenantRepository;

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
        IdpConnectionProbeOptions? probeOptions = null,
        IOptions<CentralFederationOptions>? federationOptions = null,
        ITenantUrlResolver? tenantUrlResolver = null,
        IConfiguration? configuration = null,
        ITenantRepository? tenantRepository = null
    )
    {
        _idpRepository = idpRepository;
        _httpClient = httpClient;
        _idEncryption = idEncryption;
        _stateStore = stateStore;
        _redirectUriValidator = redirectUriValidator;
        _logger = logger;
        _allowPrivateNetworks = probeOptions?.AllowPrivateNetworks ?? false;
        _federationOptions = federationOptions;
        _tenantUrlResolver = tenantUrlResolver;
        _configuration = configuration;
        _tenantRepository = tenantRepository;
    }

    /// <inheritdoc />
    public Task<OidcChallengeResult> CreateChallengeAsync(
        Guid identityProviderId,
        string callbackUrl,
        string purpose = ExternalAuthPurposes.Login,
        Guid? linkAdminId = null,
        Guid? linkTenantId = null,
        CancellationToken ct = default
    ) =>
        CreateChallengeWithContextAsync(
            identityProviderId,
            callbackUrl,
            context: null,
            purpose: purpose,
            linkAdminId: linkAdminId,
            linkTenantId: linkTenantId,
            ct: ct
        );

    /// <inheritdoc />
    public async Task<OidcUserInfo> HandleCallbackAsync(
        Guid identityProviderId,
        string authorizationCode,
        string state,
        string callbackUrl,
        CancellationToken ct = default
    )
    {
        var ticket = await _stateStore.ConsumeAsync(state, ct)
            ?? throw new InvalidOperationException("SSO state is invalid, expired or already used");

        if (!string.IsNullOrEmpty(ticket.ApiTxNonceHash))
        {
            var csrfEx = new InvalidOperationException(
                "SSO request CSRF binding verification failed."
            );
            csrfEx.Data["ErrorCode"] = "SSO_CSRF_FAILED";
            throw csrfEx;
        }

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

        return await CompleteCallbackWithTicketAsync(
            idp,
            protocol,
            ticket,
            authorizationCode,
            redirectUri,
            ct
        );
    }

    private async Task<IdentityProvider> LoadAndValidateProviderAsync(
        Guid identityProviderId,
        CancellationToken ct
    )
    {
        using var rlsScope = RlsElevationScope.BeginAmbient(
            RlsElevationReason.PreAuthLookup,
            "OidcClientService.LoadAndValidateProvider"
        );
        var idp = await _idpRepository.GetByIdAsync(identityProviderId, ct)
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
