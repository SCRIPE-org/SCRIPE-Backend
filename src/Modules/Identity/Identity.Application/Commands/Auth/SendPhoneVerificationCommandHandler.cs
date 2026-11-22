using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for <see cref="SendPhoneVerificationCommand"/>.
/// Always returns a uniform <see cref="OtpSendResponse"/> (<c>Sent = true</c>) across unknown,
/// already-verified, cooldown-suppressed, and eligible phone numbers to prevent account enumeration.
/// </summary>
public sealed class SendPhoneVerificationCommandHandler
    : IRequestHandler<SendPhoneVerificationCommand, Result<OtpSendResponse>>
{
    private readonly IOtpService _otpService;
    private readonly ISmsSender _smsSender;
    private readonly IUserRepository _userRepository;
    private readonly ILogger<SendPhoneVerificationCommandHandler>? _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="SendPhoneVerificationCommandHandler"/> class.
    /// </summary>
    public SendPhoneVerificationCommandHandler(
        IOtpService otpService,
        ISmsSender smsSender,
        IUserRepository userRepository,
        ILocalizer localizer,
        ILogger<SendPhoneVerificationCommandHandler>? logger = null
    )
    {
        _otpService = otpService;
        _smsSender = smsSender;
        _userRepository = userRepository;
        _ = localizer;
        _logger = logger;
    }

    /// <summary>
    /// Handles the send phone verification operation.
    /// </summary>
    public async Task<Result<OtpSendResponse>> Handle(
        SendPhoneVerificationCommand request,
        CancellationToken ct
    )
    {
        // Uniform anti-enumeration response across missing, inactive, or already-verified phones
        var user = await _userRepository.GetByPhoneNumberAsync(request.PhoneNumber, ct);
        if (user is null || user.IsDeleted || !user.IsActive || user.IsPhoneVerified)
        {
            return new OtpSendResponse(true, null, null);
        }

        // Enforce per-recipient OTP cooldown silently (IP phone-otp-send limiter handles 429 uniformly)
        var canSend = await _otpService.CanSendOtpAsync(
            request.PhoneNumber,
            OtpPurpose.PhoneVerification,
            ct
        );

        if (!canSend.CanSend)
        {
            return new OtpSendResponse(true, null, null);
        }

        var code = await _otpService.GenerateOtpAsync(
            user.Id,
            null,
            user.Email ?? request.PhoneNumber,
            request.PhoneNumber,
            OtpPurpose.PhoneVerification,
            ct
        );

        try
        {
            await _smsSender.SendSmsAsync(
                request.PhoneNumber,
                $"Your verification code is: {code}",
                ct
            );
        }
        catch (Exception ex)
        {
            _logger?.LogError(
                ex,
                "Failed to dispatch verification SMS; returning uniform response to avoid enumeration"
            );
        }

        return new OtpSendResponse(true, null, null);
    }
}
