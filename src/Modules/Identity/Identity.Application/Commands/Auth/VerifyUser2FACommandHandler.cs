using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Executes the business operations for processing the <see cref="VerifyUser2FACommand"/> command.
/// Integrates with atomic database tracking changes, and localized response localization codes to validate rules, update records, and persist changes.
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
        _l = localizer;
    }

    /// <summary>
    /// Handles the verify user2 f a operation.
    /// </summary>
    public async Task<Result<TokenResponse>> Handle(
        VerifyUser2FACommand request,
        CancellationToken ct
    )
    {
        // 1. Validate Credentials First (Prevent probing)
        var user = await _userRepository.GetByUsernameOrEmailAsync(request.Username, ct);
        if (user == null || !_passwordHasher.Verify(request.Password, user.PasswordHash))
        {
            return Result.Failure<TokenResponse>(
                Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"])
            );
        }

        if (!user.IsTwoFactorEnabled || string.IsNullOrEmpty(user.TwoFactorSecret))
        {
            // Fallback to normal login if 2FA disabled unexpectedly (should come via Login command)
            // But strict 2FA verify endpoint should probably expect it enabled.
            return Result.Failure<TokenResponse>(
                Error.Validation(ErrorCodes.TwoFactorNotEnabled, _l["twoFactor.notEnabled"])
            );
        }

        // 2. Verify Code (TOTP or Backup Code)
        bool isBackupCode = false;

        // 1. Try TOTP code first
        if (user.VerifyTotpCode(request.Code, _tfaService.VerifyCode))
        {
            // Valid TOTP
        }
        else if (user.VerifyAndConsumeBackupCode(request.Code, _tfaService.HashBackupCode))
        {
            isBackupCode = true;
        }
        else
        {
            return Result.Failure<TokenResponse>(
                Error.Validation(ErrorCodes.TwoFactorInvalidCode, _l["twoFactor.invalidCode"])
            );
        }

        // 3. Prevent Replay Attacks (Code Reuse) - Only for TOTP (Backup codes are already removed)
        if (!isBackupCode)
        {
            if (!user.CheckAndTrackTotpReplay(request.Code, c => c))
            {
                return Result.Failure<TokenResponse>(
                    Error.Validation(
                        ErrorCodes.TwoFactorCodeAlreadyUsed,
                        _l["twoFactor.codeAlreadyUsed"]
                    )
                );
            }
        }

        // 4. Generate Tokens
        var accessToken = _jwtService.GenerateUserToken(user.Id, user.Username, user.TenantId);
        var refreshTokenValue = _jwtService.GenerateRefreshToken();

        var refreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Token = refreshTokenValue,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            DeviceInfo = _currentUser.UserAgent ?? "2FA Verified Device",
            IpAddress = _currentUser.IpAddress,
        };

        await _refreshTokenRepository.AddAsync(refreshToken, ct);

        user.LastLoginAt = DateTime.UtcNow;
        _userRepository.Update(user);
        await _unitOfWork.SaveChangesAsync(ct);

        return new TokenResponse(accessToken, refreshTokenValue, DateTime.UtcNow.AddHours(1));
    }
}
