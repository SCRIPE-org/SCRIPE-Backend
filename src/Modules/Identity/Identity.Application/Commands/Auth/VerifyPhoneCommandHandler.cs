using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for <see cref="VerifyPhoneCommand"/>.
/// Returns a uniform <c>OTP_INVALID_OR_EXPIRED</c> validation error for both invalid OTP codes
/// and missing/deleted accounts so phone number existence cannot be enumerated.
/// </summary>
public sealed class VerifyPhoneCommandHandler : IRequestHandler<VerifyPhoneCommand, Result>
{
    private readonly IOtpService _otpService;
    private readonly IUserRepository _userRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="VerifyPhoneCommandHandler"/> class.
    /// </summary>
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

    /// <summary>
    /// Handles the verify phone operation.
    /// </summary>
    public async Task<Result> Handle(VerifyPhoneCommand request, CancellationToken ct)
    {
        var phoneNumber = request.PhoneNumber.Trim();

        var result = await _otpService.VerifyOtpAsync(
            phoneNumber,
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

        var user = await _userRepository.GetByPhoneNumberAsync(phoneNumber, ct);
        if (user is null || user.IsDeleted)
        {
            // Return the exact same error as an invalid OTP to prevent account enumeration (no 404 vs 422 oracle).
            return Result.Failure(
                Error.Validation(ErrorCodes.OtpInvalidOrExpired, _l["otp.invalidOrExpired"])
            );
        }

        user.IsPhoneVerified = true;
        _userRepository.Update(user);

        await _otpService.InvalidateAllOtpsAsync(
            phoneNumber,
            OtpPurpose.PhoneVerification,
            ct
        );

        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
