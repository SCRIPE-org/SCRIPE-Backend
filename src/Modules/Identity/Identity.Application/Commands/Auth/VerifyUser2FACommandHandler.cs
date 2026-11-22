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
using Microsoft.Extensions.Options;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Executes the business operations for processing <see cref="VerifyUser2FACommand"/>.
/// Mirrors <see cref="Verify2FACommandHandler"/> security gates: tenant suspension, account active/activated
/// status, <c>LockoutEnd</c> enforcement, failed password and TOTP attempt counting with lockout,
/// TOTP replay protection, and user-bound passwordless pending-ticket redemption.
/// </summary>
public sealed class VerifyUser2FACommandHandler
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
        ILocalizer localizer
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
                Error.Unauthorized(ErrorCodes.AccountLocked, _l["auth.accountLocked"])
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
            user.RecordFailedAttempt(
                _securityOptions.MaxFailedAttempts,
                _securityOptions.LockoutMinutes
            );
            await _unitOfWork.SaveChangesAsync(ct);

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

        // 5. Verify TOTP or Backup Code and count failures toward lockout (+ ticket failure counter)
        var isBackupCode = false;
        if (!user.VerifyTotpCode(request.Code, _tfaService.VerifyCode))
        {
            if (user.VerifyAndConsumeBackupCode(request.Code, _tfaService.HashBackupCode))
            {
                isBackupCode = true;
            }
            else
            {
                user.RecordFailedAttempt(
                    _securityOptions.MaxFailedAttempts,
                    _securityOptions.LockoutMinutes
                );
                await _unitOfWork.SaveChangesAsync(ct);
                if (isPendingPath)
                {
                    await _pendingTickets.RecordFailureAsync(pendingToken!, ct);
                }

                return Result.Failure<TokenResponse>(
                    Error.Validation(ErrorCodes.TwoFactorInvalidCode, _l["twoFactor.invalidCode"])
                );
            }
        }

        // 6. Prevent TOTP Replay Attacks (hashed, never plaintext)
        if (!isBackupCode && !user.CheckAndTrackTotpReplay(request.Code, _tfaService.HashCode))
        {
            return Result.Failure<TokenResponse>(
                Error.Validation(
                    ErrorCodes.TwoFactorCodeAlreadyUsed,
                    _l["twoFactor.codeAlreadyUsed"]
                )
            );
        }

        // 7. Single-use atomic ticket consumption before issuing session tokens
        if (isPendingPath && await _pendingTickets.ConsumeAsync(pendingToken!, ct) is null)
        {
            return Result.Failure<TokenResponse>(
                Error.Unauthorized(ErrorCodes.InvalidToken, _l["auth.tokenExpired"])
            );
        }

        // 8. Generate Tokens & reset lockout counters
        var now = DateTime.UtcNow;
        var staySignedIn = isPendingPath ? ticket!.StaySignedIn : request.StaySignedIn;
        var accessToken = _jwtService.GenerateUserToken(user.Id, user.Username, user.TenantId);
        var refreshTokenValue = _jwtService.GenerateRefreshToken();

        var refreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Token = refreshTokenValue,
            CreatedAt = now,
            ExpiresAt = staySignedIn ? now.AddDays(7) : now.AddHours(24),
            StaySignedIn = staySignedIn,
            DeviceInfo = _currentUser.UserAgent ?? "2FA Verified Device",
            IpAddress = _currentUser.IpAddress,
        };

        await _refreshTokenRepository.AddAsync(refreshToken, ct);

        user.LastLoginAt = now;
        user.ResetFailedAttempts();
        await _unitOfWork.SaveChangesAsync(ct);

        return new TokenResponse(
            accessToken,
            refreshTokenValue,
            now.AddHours(1),
            StaySignedIn: staySignedIn
        );
    }
}
