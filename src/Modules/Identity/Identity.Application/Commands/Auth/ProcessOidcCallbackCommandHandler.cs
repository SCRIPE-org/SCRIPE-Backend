using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Executes the business operations for processing the <see cref="ProcessOidcCallbackCommand"/>.
/// Resolution order (security-critical):
/// 1. the server-verified state ticket decides <c>login</c> vs <c>link</c>;
/// 2. an existing <c>(IdentityProviderId, ProviderKey == sub)</c> link always wins;
/// 3. only a <b>verified</b> email may auto-link an existing account, and never over a different already-linked subject;
/// 4. the shared <see cref="IExternalAdminSessionService"/> enforces lockout/suspension and the hybrid MFA rule.
/// </summary>
public sealed partial class ProcessOidcCallbackCommandHandler
    : IRequestHandler<ProcessOidcCallbackCommand, Result<OidcAuthResult>>
{
    private readonly IOidcClientService _oidcClientService;
    private readonly IExternalLoginRepository _externalLoginRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IUserRepository _userRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IJwtService _jwtService;
    private readonly IExternalAdminSessionService _adminSessionService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICacheService _cache;
    private readonly ILocalizer _l;
    private readonly ITwoFactorPendingTicketService? _twoFactorTickets;
    private readonly ISessionIssuerService? _sessionIssuerService;
    private readonly IAuditService? _auditService;
    private readonly ITenantRepository? _tenantRepository;
    private readonly IIdentityProviderRepository? _idpRepository;
    private readonly ITenantDomainRepository _tenantDomainRepository;

    /// <summary>
    /// Initializes a new instance of <see cref="ProcessOidcCallbackCommandHandler"/>.
    /// </summary>
    public ProcessOidcCallbackCommandHandler(
        IOidcClientService oidcClientService,
        IExternalLoginRepository externalLoginRepository,
        IAdminRepository adminRepository,
        IUserRepository userRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IJwtService jwtService,
        IExternalAdminSessionService adminSessionService,
        IIdentityUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        ICacheService cache,
        ILocalizer localizer,
        ITenantDomainRepository tenantDomainRepository,
        ITwoFactorPendingTicketService? twoFactorTickets = null,
        ISessionIssuerService? sessionIssuerService = null,
        IAuditService? auditService = null,
        ITenantRepository? tenantRepository = null,
        IIdentityProviderRepository? idpRepository = null
    )
    {
        _oidcClientService = oidcClientService;
        _externalLoginRepository = externalLoginRepository;
        _adminRepository = adminRepository;
        _userRepository = userRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _jwtService = jwtService;
        _adminSessionService = adminSessionService;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _cache = cache;
        _l = localizer;
        _twoFactorTickets = twoFactorTickets;
        _sessionIssuerService = sessionIssuerService;
        _auditService = auditService;
        _tenantRepository = tenantRepository;
        _idpRepository = idpRepository;
        _tenantDomainRepository = tenantDomainRepository;
    }

    /// <summary>
    /// Handles an OIDC / OAuth2 callback by resolving or linking an external account and issuing tokens,
    /// a workspace choice, or a pending second-factor ticket.
    /// </summary>
    public async Task<Result<OidcAuthResult>> Handle(
        ProcessOidcCallbackCommand request,
        CancellationToken ct
    )
    {
        try
        {
            OidcUserInfo userInfo;
            string effectiveProviderId;

            if (request.CentralStateOnly)
            {
                userInfo = request.PresentedApiTxNonce is null
                    ? await _oidcClientService.HandleCentralCallbackAsync(
                        request.Code,
                        request.State,
                        ct
                    )
                    : await _oidcClientService.HandleCentralCallbackAsync(
                        request.Code,
                        request.State,
                        request.PresentedApiTxNonce,
                        ct
                    );
                effectiveProviderId = _idEncryption.Encrypt(userInfo.IdentityProviderId);
            }
            else
            {
                var providerIdGuid = _idEncryption.TryDecrypt(request.ProviderId);
                if (providerIdGuid is null)
                {
                    return Result.Failure<OidcAuthResult>(
                        Error.Validation(
                            ErrorCodes.InvalidId,
                            _l["entity.invalidId", new { entity = _l.Entity("identityProvider") }]
                        )
                    );
                }

                // Consumes the single-use server-side state ticket and verifies nonce / PKCE / redirect URI.
                userInfo = await _oidcClientService.HandleCallbackAsync(
                    providerIdGuid.Value,
                    request.Code,
                    request.State,
                    request.CallbackUrl,
                    ct
                );
                effectiveProviderId = request.ProviderId;
            }

            var effectiveRequest = request with
            {
                ProviderId = effectiveProviderId,
                StaySignedIn = request.StaySignedIn || userInfo.StaySignedIn,
            };

            Result<OidcAuthResult> result;
            if (userInfo.Purpose == ExternalAuthPurposes.Link)
            {
                result = await LinkExternalIdentityAsync(userInfo, request, ct);
                return AttachTicketMetadata(result, userInfo, effectiveProviderId);
            }

            if (!userInfo.EnabledForAdmins && !userInfo.EnabledForUsers)
            {
                return Result.Failure<OidcAuthResult>(
                    Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"])
                );
            }

            // (IdentityProviderId, ProviderKey) first — the stable IdP subject, never the email.
            var linkedLogins = await FindLinkedLoginsAsync(userInfo, ct);
            if (linkedLogins.Count > 0)
            {
                result = await SignInExistingLoginsAsync(
                    linkedLogins,
                    userInfo,
                    effectiveRequest,
                    ct
                );
                return await FinalizeCallbackResultAsync(result, userInfo, effectiveProviderId, ct);
            }

            var noLinkedAccount = new OidcAuthResult(
                RequiresWorkspaceSelection: false,
                NoLinkedAccount: true,
                ProviderName: userInfo.ProviderName,
                Email: userInfo.Email,
                Name: userInfo.Name,
                ProviderKey: userInfo.Subject,
                IdentityProviderId: effectiveProviderId
            );

            if (string.IsNullOrEmpty(userInfo.Email))
            {
                return Result.Failure<OidcAuthResult>(
                    Error.Validation(ErrorCodes.ValidationFailed, _l["sso.missingClaims"])
                );
            }

            // An unverified email proves nothing about mailbox ownership: never auto-link on it.
            if (!userInfo.EmailVerified)
                return AttachTicketMetadata(noLinkedAccount, userInfo, effectiveProviderId);

            var activeAdmins = userInfo.EnabledForAdmins
                ? await ResolveActiveAdminsAsync(userInfo, ct)
                : [];
            if (activeAdmins.Count > 0)
            {
                var ensured = await EnsureAdminExternalLoginsAsync(activeAdmins, userInfo, ct);
                if (ensured is not null)
                    return Result.Failure<OidcAuthResult>(ensured);

                result =
                    activeAdmins.Count > 1
                        ? await CreateWorkspaceSelectionResultAsync(
                            activeAdmins,
                            userInfo,
                            effectiveProviderId,
                            effectiveRequest.StaySignedIn,
                            ct
                        )
                        : await CompleteAdminLoginAsync(
                            activeAdmins[0].Id,
                            userInfo,
                            effectiveRequest.StaySignedIn,
                            effectiveRequest.IpAddress,
                            ct,
                            activeAdmins[0]
                        );
                return await FinalizeCallbackResultAsync(result, userInfo, effectiveProviderId, ct);
            }

            if (!userInfo.EnabledForUsers)
                return AttachTicketMetadata(noLinkedAccount, userInfo, effectiveProviderId);

            var autoLink = await FindOrAutoLinkUserAsync(userInfo, ct);
            if (autoLink.Failure is not null)
                return Result.Failure<OidcAuthResult>(autoLink.Failure);
            if (autoLink.Login?.UserId is { } userId)
            {
                result = await IssueUserTokensAsync(
                    userId,
                    userInfo,
                    effectiveRequest.StaySignedIn,
                    effectiveRequest.IpAddress,
                    ct
                );
                return await FinalizeCallbackResultAsync(result, userInfo, effectiveProviderId, ct);
            }

            return AttachTicketMetadata(noLinkedAccount, userInfo, effectiveProviderId);
        }
        catch (InvalidOperationException ex)
        {
            if (ex.Data["ErrorCode"] is string errCode && !string.IsNullOrWhiteSpace(errCode))
                return Result.Failure<OidcAuthResult>(Error.Forbidden(errCode, ex.Message));

            return Result.Failure<OidcAuthResult>(
                Error.Validation(ErrorCodes.ValidationFailed, ex.Message)
            );
        }
    }

    private async Task<Result<OidcAuthResult>> FinalizeCallbackResultAsync(
        Result<OidcAuthResult> result,
        OidcUserInfo userInfo,
        string encryptedProviderId,
        CancellationToken ct
    )
    {
        var attached = AttachTicketMetadata(result, userInfo, encryptedProviderId);
        if (
            attached.IsSuccess
            && attached.Value.Requires2FA
            && !string.IsNullOrWhiteSpace(attached.Value.TwoFactorPendingToken)
            && (
                !string.IsNullOrWhiteSpace(attached.Value.ReturnOrigin)
                || !string.IsNullOrWhiteSpace(attached.Value.BrowserBindingHash)
            )
            && _twoFactorTickets is not null
        )
        {
            await _twoFactorTickets.BindReturnContextAsync(
                attached.Value.TwoFactorPendingToken,
                attached.Value.ReturnOrigin,
                ReturnPathSanitizer.Sanitize(attached.Value.ReturnPath, "/"),
                attached.Value.BrowserBindingHash,
                ct
            );
        }

        return attached;
    }

    private static Result<OidcAuthResult> AttachTicketMetadata(
        Result<OidcAuthResult> result,
        OidcUserInfo userInfo,
        string encryptedProviderId
    )
    {
        if (result.IsFailure)
            return result;

        var val = result.Value;
        var keepPrincipalTenant =
            !val.RequiresWorkspaceSelection && !val.NoLinkedAccount && !val.Linked;
        return val with
        {
            ProviderKey = val.ProviderKey ?? userInfo.Subject,
            IdentityProviderId = val.IdentityProviderId ?? encryptedProviderId,
            ReturnOrigin = val.ReturnOrigin ?? userInfo.ReturnOrigin,
            ReturnPath = val.ReturnPath ?? userInfo.ReturnPath,
            TargetTenantId = keepPrincipalTenant
                ? val.TargetTenantId
                : val.TargetTenantId ?? userInfo.TargetTenantId,
            TargetTenantCode = keepPrincipalTenant
                ? val.TargetTenantCode
                : val.TargetTenantCode ?? userInfo.TargetTenantCode,
            ExpectedLinkAdminId = val.ExpectedLinkAdminId ?? userInfo.LinkAdminId,
            BrowserBindingHash = val.BrowserBindingHash ?? userInfo.BrowserBindingHash,
        };
    }
}
