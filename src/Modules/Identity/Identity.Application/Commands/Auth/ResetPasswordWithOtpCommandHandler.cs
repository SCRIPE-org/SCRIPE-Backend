using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for ResetPasswordWithOtpCommand.
/// </summary>
public sealed class ResetPasswordWithOtpCommandHandler
    : IRequestHandler<ResetPasswordWithOtpCommand, Result>
{
    private readonly IOtpService _otpService;
    private readonly IUserRepository _userRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IAccountRevocationCache _revocationCache;
    private readonly IEmailSender _emailSender;
    private readonly ILogger<ResetPasswordWithOtpCommandHandler> _logger;
    private readonly ILocalizer _l;
    private readonly ITenantPasswordValidator? _passwordValidator;

    /// <summary>
    /// Initializes a new instance of the <see cref="ResetPasswordWithOtpCommandHandler"/> class.
    /// </summary>
    public ResetPasswordWithOtpCommandHandler(
        IOtpService otpService,
        IUserRepository userRepository,
        IPasswordHasher passwordHasher,
        IIdentityUnitOfWork unitOfWork,
        IRefreshTokenRepository refreshTokenRepository,
        IAccountRevocationCache revocationCache,
        IEmailSender emailSender,
        ILogger<ResetPasswordWithOtpCommandHandler> logger,
        ILocalizer localizer,
        ITenantPasswordValidator? passwordValidator = null
    )
    {
        _otpService = otpService;
        _userRepository = userRepository;
        _passwordHasher = passwordHasher;
        _unitOfWork = unitOfWork;
        _refreshTokenRepository = refreshTokenRepository;
        _revocationCache = revocationCache;
        _emailSender = emailSender;
        _logger = logger;
        _l = localizer;
        _passwordValidator = passwordValidator;
    }

    /// <summary>
    /// Handles the reset password with otp operation.
    /// </summary>
    public async Task<Result> Handle(ResetPasswordWithOtpCommand request, CancellationToken ct)
    {
        // Verify OTP
        var result = await _otpService.VerifyOtpAsync(
            request.Email,
            request.Code,
            OtpPurpose.PasswordReset,
            ct
        );

        if (!result.IsValid)
        {
            return Result.Failure(
                Error.Validation(ErrorCodes.OtpInvalidOrExpired, _l["otp.invalidOrExpired"])
            );
        }

        // Find user by email
        var user = await _userRepository.GetByEmailAsync(request.Email, ct: ct);
        if (user is null)
        {
            return Result.Failure(Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user")));
        }

        if (_passwordValidator is not null)
        {
            var policyResult = await _passwordValidator.ValidateAsync(
                request.NewPassword,
                user.TenantId,
                ct
            );
            if (policyResult.IsFailure)
            {
                return policyResult.Error;
            }
        }

        // Update password and explicitly attach modified AsNoTracking() user entity
        user.PasswordHash = _passwordHasher.Hash(request.NewPassword);

        // Invalidate all password reset OTPs
        await _otpService.InvalidateAllOtpsAsync(request.Email, OtpPurpose.PasswordReset, ct);

        // Reset failed login attempts
        user.FailedLoginAttempts = 0;
        user.LockoutEnd = null;
        _userRepository.Update(user);

        // OWASP ASVS V3.3.3: invalidate ALL active sessions after a successful password
        // reset — mirrors AdminResetPasswordWithOtpCommandHandler. Password reset is the
        // strongest signal of suspected compromise; existing refresh tokens must not
        // survive it (SF-4).
        await _refreshTokenRepository.RevokeAllForUserAsync(
            user.Id,
            "Password reset via OTP — all sessions revoked (OWASP V3.3.3)",
            ct
        );

        await _unitOfWork.SaveChangesAsync(ct);

        // Revoking the refresh tokens alone doesn't touch any access token this user's
        // devices already hold — it would otherwise stay valid for its full remaining
        // lifetime. Mark the account so the next request with that token is rejected
        // outright, mirroring RevokeSessionCommandHandler's use of the same cache.
        await _revocationCache.MarkRevokedAsync(user.Id, ct);

        // Notify the account owner a password change happened. A failed notification must
        // never fail the reset itself — same non-blocking try/catch used across this codebase's
        // other password-change paths.
        try
        {
            await _emailSender
                .ForRole(EmailSenderRole.Auth)
                .SendTemplatedEmailAsync(
                    request.Email,
                    "PasswordChanged",
                    new Dictionary<string, string>
                    {
                        { "UserName", user.FirstName ?? user.Username },
                    },
                    ct
                );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send password-changed notification email");
        }

        return Result.Success();
    }
}
