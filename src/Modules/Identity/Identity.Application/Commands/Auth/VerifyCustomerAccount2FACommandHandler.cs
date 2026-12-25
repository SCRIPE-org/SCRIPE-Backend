using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Settings;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Options;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Options;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Executes the business operations for processing <see cref="VerifyCustomerAccount2FACommand"/>.
/// Mirrors <see cref="Verify2FACommandHandler"/> security gates: tenant suspension, account active/activated
/// status, <c>LockoutEnd</c> enforcement, failed password and TOTP attempt counting with lockout,
/// TOTP replay protection, and user-bound passwordless pending-ticket redemption.
/// </summary>
public sealed partial class VerifyCustomerAccount2FACommandHandler
    : IRequestHandler<VerifyCustomerAccount2FACommand, Result<TokenResponse>>
{
    private readonly ICustomerAccountRepository _customerAccountRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IJwtService _jwtService;
    private readonly ITfaService _tfaService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly SecurityOptions _securityOptions;
    private readonly ITwoFactorPendingTicketService _pendingTickets;
    private readonly ILocalizer _l;
    private readonly ISessionIssuerService? _sessionIssuerService;
    private readonly ISecurityPolicyService? _securityPolicyService;
    private readonly IAuditService? _auditService;
    private readonly IDistributedLock? _distributedLock;
    private readonly IDistributedCache? _distributedCache;
    private readonly IExternalAuthHandoffStore? _handoffStore;
    private readonly IExternalRedirectUriValidator? _redirectUriValidator;
    private readonly ITenantDomainRepository? _tenantDomainRepository;
    private readonly IOptions<CentralFederationOptions>? _federationOptions;
    private readonly IOptions<TenancySettings>? _tenancySettings;
    private readonly IAuthOriginPolicyEvaluator? _authOriginPolicyEvaluator;

    /// <summary>
    /// Initializes a new instance of the <see cref="VerifyCustomerAccount2FACommandHandler"/> class.
    /// </summary>
    public VerifyCustomerAccount2FACommandHandler(
        ICustomerAccountRepository customerAccountRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IPasswordHasher passwordHasher,
        IJwtService jwtService,
        ITfaService tfaService,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IOptions<SecurityOptions> securityOptions,
        ITwoFactorPendingTicketService pendingTickets,
        ILocalizer localizer,
        ISessionIssuerService? sessionIssuerService = null,
        ISecurityPolicyService? securityPolicyService = null,
        IAuditService? auditService = null,
        IDistributedLock? distributedLock = null,
        IDistributedCache? distributedCache = null,
        IExternalAuthHandoffStore? handoffStore = null,
        IExternalRedirectUriValidator? redirectUriValidator = null,
        ITenantDomainRepository? tenantDomainRepository = null,
        IOptions<CentralFederationOptions>? federationOptions = null,
        IOptions<TenancySettings>? tenancySettings = null,
        IAuthOriginPolicyEvaluator? authOriginPolicyEvaluator = null
    )
    {
        _customerAccountRepository = customerAccountRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _passwordHasher = passwordHasher;
        _jwtService = jwtService;
        _tfaService = tfaService;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _securityOptions = securityOptions.Value;
        _pendingTickets = pendingTickets;
        _l = localizer;
        _sessionIssuerService = sessionIssuerService;
        _securityPolicyService = securityPolicyService;
        _auditService = auditService;
        _distributedLock = distributedLock;
        _distributedCache = distributedCache;
        _handoffStore = handoffStore;
        _redirectUriValidator = redirectUriValidator;
        _tenantDomainRepository = tenantDomainRepository;
        _federationOptions = federationOptions;
        _tenancySettings = tenancySettings;
        _authOriginPolicyEvaluator = authOriginPolicyEvaluator;
    }

    /// <summary>
    /// Handles the user two-factor authentication verification operation.
    /// </summary>
    public async Task<Result<TokenResponse>> Handle(
        VerifyCustomerAccount2FACommand request,
        CancellationToken ct
    )
    {
        var pendingToken = request.TwoFactorPendingToken;
        var isPendingPath = !string.IsNullOrWhiteSpace(pendingToken);
        if (
            !isPendingPath
            && (
                !string.IsNullOrWhiteSpace(request.ReturnOrigin)
                || !string.IsNullOrWhiteSpace(request.ReturnPath)
            )
        )
        {
            return Result.Failure<TokenResponse>(
                Error.Forbidden(
                    "HANDOFF_REQUIRES_PENDING_TICKET",
                    "Cross-origin post-MFA handoff requires a pending external authentication ticket."
                )
            );
        }

        TwoFactorPendingTicket? ticket = null;
        Identity.Domain.Entities.CustomerAccount? user;

        if (isPendingPath)
        {
            if (!string.IsNullOrEmpty(request.Password))
            {
                return Result.Failure<TokenResponse>(
                    Error.Validation(
                        ErrorCodes.ValidationFailed,
                        _l["twoFactor.pendingTokenExclusive"]
                    )
                );
            }

            ticket = await _pendingTickets.PeekAsync(pendingToken!, ct);
            // Cross-account guard: user redemption MUST reject tickets without a UserId or bound to an Admin.
            if (
                ticket is null
                || ticket.CustomerAccountId is null
                || ticket.CustomerAccountId == Guid.Empty
                || ticket.AdminId != Guid.Empty
            )
            {
                return Result.Failure<TokenResponse>(
                    Error.Unauthorized(ErrorCodes.InvalidToken, _l["auth.tokenExpired"])
                );
            }

            user = await _customerAccountRepository.GetByIdTrackedWithTenantAsync(
                ticket.CustomerAccountId.Value,
                ct
            );
            if (
                user is not null
                && !string.IsNullOrWhiteSpace(request.Username)
                && !string.Equals(
                    request.Username,
                    user.Username,
                    StringComparison.OrdinalIgnoreCase
                )
                && !string.Equals(request.Username, user.Email, StringComparison.OrdinalIgnoreCase)
            )
            {
                return Result.Failure<TokenResponse>(
                    Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"])
                );
            }
        }
        else
        {
            user = await _customerAccountRepository.GetByUsernameOrEmailAsync(request.Username, ct);
        }

        if (user is null || user.IsDeleted)
        {
            return Result.Failure<TokenResponse>(
                Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"])
            );
        }

        await using var attemptLock = await TwoFactorAttemptLockHelper.AcquireAsync(
            "customer_account",
            user.Id,
            _distributedLock,
            ct
        );
        user = await _customerAccountRepository.GetByIdTrackedWithTenantAsync(user.Id, ct) ?? user;
        SyncFreshCustomerAccountState(
            user,
            await _customerAccountRepository.GetByIdIgnoreFiltersAsync(user.Id, ct)
        );

        var eligibilityError = ValidateCustomerAccountEligibility(user);
        if (eligibilityError is not null)
            return Result.Failure<TokenResponse>(eligibilityError);

        var handoffOriginResult = await ValidateHandoffOriginAsync(
            request,
            isPendingPath,
            ticket,
            user,
            ct
        );
        if (handoffOriginResult.IsFailure)
            return handoffOriginResult.Error;
        var handoffOrigin = handoffOriginResult.Value;

        // 4. Verify password on password-based path and count failed attempts toward lockout
        if (
            !isPendingPath
            && (
                string.IsNullOrEmpty(request.Password)
                || !_passwordHasher.Verify(request.Password, user.PasswordHash)
            )
        )
        {
            await RecordCustomerAccount2FAFailureAsync(user, "Invalid password during 2FA", ct);
            return Result.Failure<TokenResponse>(
                Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"])
            );
        }

        if (!user.IsTwoFactorEnabled || string.IsNullOrEmpty(user.TwoFactorSecret))
        {
            return Result.Failure<TokenResponse>(
                Error.Validation(ErrorCodes.TwoFactorNotEnabled, _l["twoFactor.notEnabled"])
            );
        }

        // 5. Verify TOTP or Backup Code and prevent TOTP replay across steps/pods
        var totpStatus = await TotpVerificationGuard.VerifyAndTrackCustomerAccountTotpAsync(
            user,
            request.Code,
            _tfaService,
            _distributedCache,
            ct
        );
        if (totpStatus == TotpVerificationStatus.Replayed)
        {
            await LogCustomerAccountLoginAttemptAsync(
                user.Username,
                false,
                "2FA TOTP replay rejected",
                ct
            );
            return Result.Failure<TokenResponse>(
                Error.Validation(
                    ErrorCodes.TwoFactorCodeAlreadyUsed,
                    _l["twoFactor.codeAlreadyUsed"]
                )
            );
        }

        if (
            totpStatus != TotpVerificationStatus.Valid
            && !user.VerifyAndConsumeBackupCode(request.Code, _tfaService.HashBackupCode)
        )
        {
            await RecordCustomerAccount2FAFailureAsync(user, "Invalid 2FA code", ct);
            if (isPendingPath)
            {
                await _pendingTickets.RecordFailureAsync(pendingToken!, ct);
            }

            return Result.Failure<TokenResponse>(
                Error.Validation(ErrorCodes.TwoFactorInvalidCode, _l["twoFactor.invalidCode"])
            );
        }

        // 7. Single-use atomic ticket consumption before issuing session tokens
        if (isPendingPath && await _pendingTickets.ConsumeAsync(pendingToken!, ct) is null)
        {
            return Result.Failure<TokenResponse>(
                Error.Unauthorized(ErrorCodes.InvalidToken, _l["auth.tokenExpired"])
            );
        }

        var staySignedIn = isPendingPath ? ticket!.StaySignedIn : request.StaySignedIn;
        var isExternalSsoFlow =
            isPendingPath && Services.PostMfaHandoffHelper.IsFederatedSsoSource(ticket?.Source);
        return await CompleteVerifiedCustomerAccount2FASessionAsync(
            user,
            staySignedIn,
            isExternalSsoFlow,
            ticket,
            handoffOrigin,
            ct
        );
    }
}
