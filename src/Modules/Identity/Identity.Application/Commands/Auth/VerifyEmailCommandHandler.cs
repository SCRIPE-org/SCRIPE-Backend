using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for VerifyEmailCommand.
/// </summary>
public sealed class VerifyEmailCommandHandler : IRequestHandler<VerifyEmailCommand, Result>
{
    private readonly IOtpService _otpService;
    private readonly IUserRepository _userRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="VerifyEmailCommandHandler"/> class.
    /// </summary>
    public VerifyEmailCommandHandler(
        IOtpService otpService,
        IUserRepository userRepository,
        IIdentityUnitOfWork unitOfWork,
        ILocalizer localizer
    )
    {
        _otpService = otpService;
        _userRepository = userRepository;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    /// <summary>
    /// Handles the verify email operation.
    /// </summary>
    public async Task<Result> Handle(VerifyEmailCommand request, CancellationToken ct)
    {
        // Verify OTP
        var result = await _otpService.VerifyOtpAsync(
            request.Email,
            request.Code,
            OtpPurpose.EmailVerification,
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

        // Mark email as verified
        user.IsEmailVerified = true;

        // Invalidate all email verification OTPs for this user
        await _otpService.InvalidateAllOtpsAsync(request.Email, OtpPurpose.EmailVerification, ct);

        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
