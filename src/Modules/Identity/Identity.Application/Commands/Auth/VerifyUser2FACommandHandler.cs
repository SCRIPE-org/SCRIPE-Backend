using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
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
/// Executes the business operations for processing <see cref="VerifyUser2FACommand"/>.
/// Mirrors <see cref="Verify2FACommandHandler"/> security gates: tenant suspension, account active/activated
/// status, <c>LockoutEnd</c> enforcement, failed password and TOTP attempt counting with lockout,
/// TOTP replay protection, and user-bound passwordless pending-ticket redemption.
/// </summary>
public sealed partial class VerifyUser2FACommandHandler
    : IRequestHandler<VerifyUser2FACommand, Result<TokenResponse>>
{
    private readonly IUserRepository _userRepository;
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

    /// <summary>
    /// Initializes a new instance of the <see cref="VerifyUser2FACommandHandler"/> class.
    /// </summary>
    public VerifyUser2FACommandHandler(
        IUserRepository userRepository,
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
        IDistributedCache? distributedCache = null
    )
    {
        _userRepository = userRepository;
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
    }

    /// <summary>
    /// Handles the user two-factor authentication verification operation.
    /// </summary>
    public async Task<Result<TokenResponse>> Handle(
        VerifyUser2FACommand request,
        CancellationToken ct
    )
    {
        var pendingToken = request.TwoFactorPendingToken;
        var isPendingPath = !string.IsNullOrWhiteSpace(pendingToken);
        TwoFactorPendingTicket? ticket = null;
        Identity.Domain.Entities.User? user;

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
                || ticket.UserId is null
                || ticket.UserId == Guid.Empty
                || ticket.AdminId != Guid.Empty
            )
            {
                return Result.Failure<TokenResponse>(
                    Error.Unauthorized(ErrorCodes.InvalidToken, _l["auth.tokenExpired"])
                );
            }

            user = await _userRepository.GetByIdTrackedWithTenantAsync(ticket.UserId.Value, ct);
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
            user = await _userRepository.GetByUsernameOrEmailAsync(request.Username, ct);
        }

        if (user is null || user.IsDeleted)
        {
            return Result.Failure<TokenResponse>(
                Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"])
            );
        }

        await using var attemptLock = await TwoFactorAttemptLockHelper.AcquireAsync(
            "user",
            user.Id,
            _distributedLock,
            ct
        );
        user = await _userRepository.GetByIdTrackedWithTenantAsync(user.Id, ct) ?? user;
        var freshUser = await _userRepository.GetByIdIgnoreFiltersAsync(user.Id, ct);
        if (freshUser is not null && !ReferenceEquals(freshUser, user))
        {
            user.IsTwoFactorEnabled = freshUser.IsTwoFactorEnabled;
            user.TwoFactorSecret = freshUser.TwoFactorSecret;
            user.BackupCodesJson = freshUser.BackupCodesJson;
            user.LastTwoFactorCodeUsed = freshUser.LastTwoFactorCodeUsed;
            user.LastTwoFactorCodeUsedAt = freshUser.LastTwoFactorCodeUsedAt;
            user.FailedLoginAttempts = freshUser.FailedLoginAttempts;
            user.LockoutEnd = freshUser.LockoutEnd;
        }

        // 1. Check tenant suspension / deactivation FIRST
        if (user.Tenant is not null && user.Tenant.IsSuspended)
        {
            var isCanceled = user.Tenant.SuspensionType == "Canceled";
            var locKey = isCanceled ? "auth.tenantCanceled" : "auth.tenantSuspended";
            return Result.Failure<TokenResponse>(
                Error.Unauthorized(ErrorCodes.AccountDeactivated, _l[locKey])
            );
        }

        if (user.Tenant is not null && (!user.Tenant.IsActive || user.Tenant.IsDeleted))
        {
            return Result.Failure<TokenResponse>(
                Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantDeactivated"])
            );
        }

        // 2. Block inactive or unactivated users
        if (!user.IsActive || !user.IsAccountActivated)
        {
            return Result.Failure<TokenResponse>(
                Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"])
            );
        }

        // 3. Enforce account lockout BEFORE checking password or TOTP (blocks oracle probing)
        if (user.LockoutEnd.HasValue && user.LockoutEnd > DateTime.UtcNow)
        {
            return Result.Failure<TokenResponse>(
                Error.Unauthorized(
                    ErrorCodes.AccountLocked,
                    AccountLockoutRecordingHelper.FormatAccountLockedMessage(_l, user.LockoutEnd)
                )
            );
        }

        // 4. Verify password on password-based path and count failed attempts toward lockout
        if (
            !isPendingPath
            && (
                string.IsNullOrEmpty(request.Password)
                || !_passwordHasher.Verify(request.Password, user.PasswordHash)
            )
        )
        {
            await RecordUser2FAFailureAsync(user, "Invalid password during 2FA", ct);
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
        var totpStatus = await TotpVerificationGuard.VerifyAndTrackUserTotpAsync(
            user,
            request.Code,
            _tfaService,
            _distributedCache,
            ct
        );
        if (totpStatus == TotpVerificationStatus.Replayed)
        {
            await LogUserLoginAttemptAsync(user.Username, false, "2FA TOTP replay rejected", ct);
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
            await RecordUser2FAFailureAsync(user, "Invalid 2FA code", ct);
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
        if (_sessionIssuerService is not null)
        {
            var session = await _sessionIssuerService.IssueUserSessionAsync(
                new UserSessionIssueRequest(
                    User: user,
                    StaySignedIn: staySignedIn,
                    DeviceInfo: _currentUser.UserAgent ?? "2FA Verified Device",
                    IpAddress: _currentUser.IpAddress,
                    EnforceMfaChallenge: false,
                    TrustIdpMfa: true,
                    MfaSatisfied: true,
                    CheckPasswordExpiry: true,
                    EnforceConcurrentSessionLimit: true,
                    CommitUnitOfWork: true,
                    RecordLoginActivity: true
                ),
                ct
            );
            if (session.IsFailure)
                return session.Error;

            await LogUserLoginAttemptAsync(user.Username, true, null, ct);
            return session.Value.Tokens;
        }

        // 8. Fallback token issuance when ISessionIssuerService is not injected (unit tests)
        return await IssueUser2FAFallbackTokensAsync(user, staySignedIn, ct);
    }
}
