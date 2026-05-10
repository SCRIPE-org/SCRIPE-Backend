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
/// Handler for VerifyPhoneCommand.
/// </summary>
public sealed class VerifyPhoneCommandHandler : ICommandHandler<VerifyPhoneCommand>
{
    private readonly IOtpService _otpService;
    private readonly IUserRepository _userRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public VerifyPhoneCommandHandler(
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

    public async Task<Result> Handle(VerifyPhoneCommand request, CancellationToken ct)
    {
        // Verify OTP
        var result = await _otpService.VerifyOtpAsync(
            request.PhoneNumber,
            request.Code,
            OtpPurpose.PhoneVerification,
            ct
        );

        if (!result.IsValid)
        {
            return Result.Failure(
                Error.Validation(ErrorCodes.OtpInvalidOrExpired, _l["otp.invalidOrExpired"])
            );
        }

        // Find user by phone number
        var user = await _userRepository.GetByPhoneNumberAsync(request.PhoneNumber, ct);
        if (user is null)
        {
            return Result.Failure(Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user")));
        }

        // Mark phone as verified
        user.IsPhoneVerified = true;

        // Invalidate all phone verification OTPs for this user
        await _otpService.InvalidateAllOtpsAsync(
            request.PhoneNumber,
            OtpPurpose.PhoneVerification,
            ct
        );

        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
