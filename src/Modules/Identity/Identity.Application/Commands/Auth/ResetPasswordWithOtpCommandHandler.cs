using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for ResetPasswordWithOtpCommand.
/// </summary>
public sealed class ResetPasswordWithOtpCommandHandler
    : ICommandHandler<ResetPasswordWithOtpCommand>
{
    private readonly IOtpService _otpService;
    private readonly IUserRepository _userRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public ResetPasswordWithOtpCommandHandler(
        IOtpService otpService,
        IUserRepository userRepository,
        IPasswordHasher passwordHasher,
        IIdentityUnitOfWork unitOfWork,
        ILocalizer localizer
    )
    {
        _otpService = otpService;
        _userRepository = userRepository;
        _passwordHasher = passwordHasher;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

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
        var user = await _userRepository.GetByEmailAsync(request.Email, ct);
        if (user is null)
        {
            return Result.Failure(Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user")));
        }

        // Update password
        user.PasswordHash = _passwordHasher.Hash(request.NewPassword);

        // Invalidate all password reset OTPs
        await _otpService.InvalidateAllOtpsAsync(request.Email, OtpPurpose.PasswordReset, ct);

        // Reset failed login attempts
        user.FailedLoginAttempts = 0;
        user.LockoutEnd = null;

        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
