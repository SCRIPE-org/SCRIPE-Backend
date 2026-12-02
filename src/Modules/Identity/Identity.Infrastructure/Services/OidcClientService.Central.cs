using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Central GET callback and context-aware challenge initiation for <see cref="OidcClientService"/>.
/// </summary>
public sealed partial class OidcClientService
{
    /// <inheritdoc />
    public async Task<OidcChallengeResult> CreateChallengeWithContextAsync(
        Guid identityProviderId,
        string callbackUrl,
        ExternalLoginInitiationContext? context = null,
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

        var redirectUri = idp.RedirectUri;
        if (string.IsNullOrWhiteSpace(redirectUri))
        {
            var centralCallbackActive =
                _federationOptions?.Value.IsCentralOidcCallbackActive ?? false;
            var isCanonicalApiCallback =
                centralCallbackActive && IsTrustedCanonicalApiCallback(callbackUrl);
            if (
                !isCanonicalApiCallback
                && !await _redirectUriValidator.IsAllowedAsync(callbackUrl, ct)
            )
                throw new InvalidOperationException("Redirect URI is not allowed");

            redirectUri = callbackUrl;
        }

        var returnOrigin = await ResolveValidatedReturnOriginAsync(
            idp,
            callbackUrl,
            context?.ReturnOrigin,
            ct
        );
        var defaultPath = purpose == ExternalAuthPurposes.Link ? "/account/security" : "/";
        var returnPath = ReturnPathSanitizer.Sanitize(context?.ReturnPath, defaultPath);

        Guid? targetTenantId = null;
        if (!string.IsNullOrWhiteSpace(context?.TargetTenantId))
        {
            targetTenantId = _idEncryption.TryDecrypt(context.TargetTenantId.Trim());
            if (targetTenantId is null || targetTenantId == Guid.Empty)
                throw new InvalidOperationException("Target workspace identifier is invalid.");
        }

        if (purpose == ExternalAuthPurposes.Login)
        {
            var (targetError, resolvedTargetTenantId) =
                await Identity.Application.Services.ExternalProviderTenantPolicy.ValidateInitiationTargetAsync(
                    idp,
                    targetTenantId,
                    context?.TargetTenantCode,
                    _tenantRepository,
                    ct,
                    _idpRepository
                );
            if (targetError is not null)
                throw new InvalidOperationException(targetError.Message);

            targetTenantId = resolvedTargetTenantId;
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
                ReturnOrigin = returnOrigin,
                ReturnPath = returnPath,
                TargetTenantId = targetTenantId,
                TargetTenantCode = context?.TargetTenantCode?.Trim(),
                StaySignedIn = context?.StaySignedIn ?? false,
                ExpectedPrincipalType = context?.ExpectedPrincipalType,
                BrowserBindingHash =
                    purpose == ExternalAuthPurposes.Login ? context?.BrowserBindingHash : null,
                ApiTxNonceHash =
                    purpose == ExternalAuthPurposes.Login ? context?.ApiTxNonceHash : null,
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

        var hideVerifier = _federationOptions?.Value.IsCentralOidcCallbackActive ?? false;
        return new OidcChallengeResult
        {
            AuthorizationUrl = authUrl,
            CodeVerifier = hideVerifier ? null : codeVerifier,
            State = state,
        };
    }

    /// <inheritdoc />
    public Task<OidcUserInfo> HandleCentralCallbackAsync(
        string authorizationCode,
        string state,
        CancellationToken ct = default
    ) => HandleCentralCallbackAsync(authorizationCode, state, presentedApiTxNonce: null, ct);

    /// <inheritdoc />
    public async Task<OidcUserInfo> HandleCentralCallbackAsync(
        string authorizationCode,
        string state,
        string? presentedApiTxNonce,
        CancellationToken ct = default
    )
    {
        var ticket =
            await _stateStore.ConsumeAsync(state, ct)
            ?? throw new InvalidOperationException("SSO state is invalid, expired or already used");

        if (
            !string.IsNullOrEmpty(ticket.ApiTxNonceHash)
            && !ExternalAuthTokenHash.VerifyBindingHash(ticket.ApiTxNonceHash, presentedApiTxNonce)
        )
        {
            var csrfEx = new InvalidOperationException(
                "SSO request CSRF binding verification failed."
            );
            csrfEx.Data["ErrorCode"] = "SSO_CSRF_FAILED";
            throw csrfEx;
        }

        if (ticket.IdentityProviderId == Guid.Empty)
            throw new InvalidOperationException("SSO state is missing identity provider binding");

        var idp = await LoadAndValidateProviderAsync(ticket.IdentityProviderId, ct);
        var protocol = ResolveProtocol(idp);
        if (!string.Equals(ticket.Protocol, protocol, StringComparison.Ordinal))
            throw new InvalidOperationException("SSO state was issued for a different protocol");

        if (string.IsNullOrWhiteSpace(ticket.RedirectUri))
            throw new InvalidOperationException("SSO state is missing its redirect URI binding");

        return await CompleteCallbackWithTicketAsync(
            idp,
            protocol,
            ticket,
            authorizationCode,
            ticket.RedirectUri,
            ct
        );
    }
}
