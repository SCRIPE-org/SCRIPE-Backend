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
/// TOTP replay protection, and account-bound passwordless pending-ticket redemption.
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
    /// Verifies two-factor authentication for a customer account.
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
        Identity.Domain.Entities.CustomerAccount? customerAccount;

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
            // Require a customer account ticket with no operational user binding.
            if (
                ticket is null
                || ticket.CustomerAccountId is null
                || ticket.CustomerAccountId == Guid.Empty
                || ticket.UserId != Guid.Empty
            )
            {
                return Result.Failure<TokenResponse>(
                    Error.Unauthorized(ErrorCodes.InvalidToken, _l["auth.tokenExpired"])
                );
            }

            customerAccount = await _customerAccountRepository.GetByIdTrackedWithTenantAsync(
                ticket.CustomerAccountId.Value,
                ct
            );
            if (
                customerAccount is not null
                && !string.IsNullOrWhiteSpace(request.Username)
                && !string.Equals(
                    request.Username,
                    customerAccount.Username,
                    StringComparison.OrdinalIgnoreCase
                )
                && !string.Equals(
                    request.Username,
                    customerAccount.Email,
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                return Result.Failure<TokenResponse>(
                    Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"])
                );
            }
        }
        else
        {
            customerAccount = await _customerAccountRepository.GetByUsernameOrEmailAsync(
                request.Username,
                ct
            );
        }

        if (customerAccount is null || customerAccount.IsDeleted)
        {
            return Result.Failure<TokenResponse>(
                Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"])
            );
        }

        await using var attemptLock = await TwoFactorAttemptLockHelper.AcquireAsync(
            "customer_account",
            customerAccount.Id,
            _distributedLock,
            ct
        );
        customerAccount = await _customerAccountRepository.GetByIdTrackedWithTenantAsync(
            customerAccount.Id,
            ct
        ) ?? customerAccount;
        SyncFreshCustomerAccountState(
            customerAccount,
            await _customerAccountRepository.GetByIdIgnoreFiltersAsync(customerAccount.Id, ct)
        );

        var eligibilityError = ValidateCustomerAccountEligibility(customerAccount);
        if (eligibilityError is not null)
            return Result.Failure<TokenResponse>(eligibilityError);

        var handoffOriginResult = await ValidateHandoffOriginAsync(
            request,
            isPendingPath,
            ticket,
            customerAccount,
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
                || !_passwordHasher.Verify(request.Password, customerAccount.PasswordHash)
            )
        )
        {
            await RecordCustomerAccount2FAFailureAsync(
                customerAccount,
                "Invalid password during 2FA",
                ct
            );
            return Result.Failure<TokenResponse>(
                Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"])
            );
        }

        if (
            !customerAccount.IsTwoFactorEnabled
            || string.IsNullOrEmpty(customerAccount.TwoFactorSecret)
        )
        {
            return Result.Failure<TokenResponse>(
                Error.Validation(ErrorCodes.TwoFactorNotEnabled, _l["twoFactor.notEnabled"])
            );
        }

        // 5. Verify TOTP or Backup Code and prevent TOTP replay across steps/pods
        var totpStatus = await TotpVerificationGuard.VerifyAndTrackCustomerAccountTotpAsync(
            customerAccount,
            request.Code,
            _tfaService,
            _distributedCache,
            ct
        );
        if (totpStatus == TotpVerificationStatus.Replayed)
        {
            await LogCustomerAccountLoginAttemptAsync(
                customerAccount.Username,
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
            && !customerAccount.VerifyAndConsumeBackupCode(request.Code, _tfaService.HashBackupCode)
        )
        {
            await RecordCustomerAccount2FAFailureAsync(customerAccount, "Invalid 2FA code", ct);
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
            customerAccount,
            staySignedIn,
            isExternalSsoFlow,
            ticket,
            handoffOrigin,
            ct
        );
    }
}
