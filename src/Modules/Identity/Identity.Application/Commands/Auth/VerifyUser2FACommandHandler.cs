using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using AstraFlow.Mediator;
using Core.Application.Cqrs;

namespace Identity.Application.Commands.Auth;

public class VerifyUser2FACommandHandler
    : ICommandHandler<VerifyUser2FACommand, TokenResponse>
{
    private readonly IUserRepository _userRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IJwtService _jwtService;
    private readonly ITfaService _tfaService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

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
        bool isValid = _tfaService.VerifyCode(user.TwoFactorSecret, request.Code);

        // Check backup codes if TOTP failed
        if (!isValid && !string.IsNullOrEmpty(user.BackupCodesJson))
        {
            var hashedCode = _tfaService.HashBackupCode(request.Code);
            var backupCodes = System.Text.Json.JsonSerializer.Deserialize<List<string>>(
                user.BackupCodesJson
            );

            if (backupCodes != null && backupCodes.Contains(hashedCode))
            {
                isValid = true;
                isBackupCode = true;
                // Remove used backup code
                backupCodes.Remove(hashedCode);
                user.BackupCodesJson = System.Text.Json.JsonSerializer.Serialize(backupCodes);
            }
        }

        if (!isValid)
        {
            return Result.Failure<TokenResponse>(
                Error.Validation(ErrorCodes.TwoFactorInvalidCode, _l["twoFactor.invalidCode"])
            );
        }

        // 3. Prevent Replay Attacks (Code Reuse) - Only for TOTP (Backup codes are already removed)
        if (!isBackupCode)
        {
            // Simple prevention: Store last valid code and time
            if (
                user.LastTwoFactorCodeUsed == request.Code
                && user.LastTwoFactorCodeUsedAt.HasValue
                && user.LastTwoFactorCodeUsedAt.Value > DateTime.UtcNow.AddSeconds(-60)
            )
            {
                return Result.Failure<TokenResponse>(
                    Error.Validation(
                        ErrorCodes.TwoFactorCodeAlreadyUsed,
                        _l["twoFactor.codeAlreadyUsed"]
                    )
                );
            }

            user.LastTwoFactorCodeUsed = request.Code;
            user.LastTwoFactorCodeUsedAt = DateTime.UtcNow;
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
