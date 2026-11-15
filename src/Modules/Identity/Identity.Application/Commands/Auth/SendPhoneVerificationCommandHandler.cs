using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for SendPhoneVerificationCommand.
/// </summary>
public sealed class SendPhoneVerificationCommandHandler
    : IRequestHandler<SendPhoneVerificationCommand, Result<OtpSendResponse>>
{
    private readonly IOtpService _otpService;
    private readonly ISmsSender _smsSender;
    private readonly IUserRepository _userRepository;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="SendPhoneVerificationCommandHandler"/> class.
    /// </summary>
    public SendPhoneVerificationCommandHandler(
        IOtpService otpService,
        ISmsSender smsSender,
        IUserRepository userRepository,
        ILocalizer localizer
    )
    {
        _otpService = otpService;
        _smsSender = smsSender;
        _userRepository = userRepository;
        _l = localizer;
    }

    /// <summary>
    /// Handles the send phone verification operation.
    /// </summary>
    public async Task<Result<OtpSendResponse>> Handle(
        SendPhoneVerificationCommand request,
        CancellationToken ct
    )
    {
        // Check if user exists
        var user = await _userRepository.GetByPhoneNumberAsync(request.PhoneNumber, ct);
        if (user is null)
        {
            // Don't reveal whether phone exists
            return new OtpSendResponse(true, null, null);
        }

        // Check if already verified
        if (user.IsPhoneVerified)
        {
            return new OtpSendResponse(false, _l["verification.phoneAlreadyVerified"], null);
        }

        // Check rate limiting
        var canSend = await _otpService.CanSendOtpAsync(
            request.PhoneNumber,
            OtpPurpose.PhoneVerification,
            ct
        );

        if (!canSend.CanSend)
        {
            return new OtpSendResponse(false, canSend.Message, canSend.RetryAfterSeconds);
        }

        // Generate OTP
        var code = await _otpService.GenerateOtpAsync(
            user.Id,
            null,
            user.Email ?? request.PhoneNumber,
            request.PhoneNumber,
            OtpPurpose.PhoneVerification,
            ct
        );

        // Send SMS
        await _smsSender.SendSmsAsync(
            request.PhoneNumber,
            $"Your verification code is: {code}",
            ct
        );

        return new OtpSendResponse(true, null, null);
    }
}
