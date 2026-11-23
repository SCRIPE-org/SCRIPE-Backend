using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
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
        ITwoFactorPendingTicketService? twoFactorTickets = null,
        ISessionIssuerService? sessionIssuerService = null,
        IAuditService? auditService = null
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
            var userInfo = await _oidcClientService.HandleCallbackAsync(
                providerIdGuid.Value,
                request.Code,
                request.State,
                request.CallbackUrl,
                ct
            );

            if (userInfo.Purpose == ExternalAuthPurposes.Link)
                return await LinkExternalIdentityAsync(userInfo, ct);

            if (!userInfo.EnabledForAdmins && !userInfo.EnabledForUsers)
            {
                return Result.Failure<OidcAuthResult>(
                    Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"])
                );
            }

            // (IdentityProviderId, ProviderKey) first — the stable IdP subject, never the email.
            var linkedLogins = await FindLinkedLoginsAsync(userInfo, ct);
            if (linkedLogins.Count > 0)
                return await SignInExistingLoginsAsync(linkedLogins, userInfo, request, ct);

            var noLinkedAccount = new OidcAuthResult(
                RequiresWorkspaceSelection: false,
                NoLinkedAccount: true,
                ProviderName: userInfo.ProviderName,
                Email: userInfo.Email,
                Name: userInfo.Name,
                ProviderKey: userInfo.Subject,
                IdentityProviderId: request.ProviderId
            );

            if (string.IsNullOrEmpty(userInfo.Email))
            {
                return Result.Failure<OidcAuthResult>(
                    Error.Validation(ErrorCodes.ValidationFailed, _l["sso.missingClaims"])
                );
            }

            // An unverified email proves nothing about mailbox ownership: never auto-link on it.
            if (!userInfo.EmailVerified)
                return noLinkedAccount;

            var activeAdmins = userInfo.EnabledForAdmins
                ? await ResolveActiveAdminsAsync(userInfo, ct)
                : [];
            if (activeAdmins.Count > 0)
            {
                var ensured = await EnsureAdminExternalLoginsAsync(activeAdmins, userInfo, ct);
                if (ensured is not null)
                    return Result.Failure<OidcAuthResult>(ensured);

                if (activeAdmins.Count > 1)
                {
                    return await CreateWorkspaceSelectionResultAsync(
                        activeAdmins,
                        userInfo,
                        request.ProviderId,
                        request.StaySignedIn,
                        ct
                    );
                }

                return await CompleteAdminLoginAsync(
                    activeAdmins[0].Id,
                    userInfo,
                    request.StaySignedIn,
                    request.IpAddress,
                    ct
                );
            }

            if (!userInfo.EnabledForUsers)
                return noLinkedAccount;

            var autoLink = await FindOrAutoLinkUserAsync(userInfo, ct);
            if (autoLink.Failure is not null)
                return Result.Failure<OidcAuthResult>(autoLink.Failure);
            if (autoLink.Login?.UserId is { } userId)
            {
                return await IssueUserTokensAsync(
                    userId,
                    userInfo,
                    request.StaySignedIn,
                    request.IpAddress,
                    ct
                );
            }

            return noLinkedAccount;
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<OidcAuthResult>(
                Error.Validation(ErrorCodes.ValidationFailed, ex.Message)
            );
        }
    }
}
