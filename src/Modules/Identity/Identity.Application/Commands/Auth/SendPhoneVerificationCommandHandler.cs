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
    private readonly ISecurityPolicyService _securityPolicyService;
    private readonly ILogger<SendPhoneVerificationCommandHandler>? _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="SendPhoneVerificationCommandHandler"/> class.
    /// </summary>
    public SendPhoneVerificationCommandHandler(
        IOtpService otpService,
        ISmsSender smsSender,
        IUserRepository userRepository,
        ILocalizer localizer,
        ISecurityPolicyService securityPolicyService,
        ILogger<SendPhoneVerificationCommandHandler>? logger = null
    )
    {
        _otpService = otpService;
        _smsSender = smsSender;
        _userRepository = userRepository;
        _ = localizer;
        _securityPolicyService = securityPolicyService;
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
        var phoneNumber = request.PhoneNumber.Trim();

        // Uniform anti-enumeration response across missing, inactive, or already-verified phones
        var user = await _userRepository.GetByPhoneNumberAsync(phoneNumber, ct);
        if (user is null || user.IsDeleted || !user.IsActive || user.IsPhoneVerified)
        {
            return new OtpSendResponse(true, null, null);
        }

        // Key PhoneVerification challenges by normalized phone number so cooldown and verify lookups agree.
        var canSend = await _otpService.CanSendOtpAsync(
            phoneNumber,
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
            phoneNumber,
            phoneNumber,
            OtpPurpose.PhoneVerification,
            ct
        );

        var policy = await _securityPolicyService.GetEffectivePolicyAsync(user.TenantId, ct);
        var expiryMinutes = Math.Max(1, policy?.Verification.OtpExpirationMinutes ?? 10);

        try
        {
            await _smsSender.SendSmsAsync(
                phoneNumber,
                $"Your Scripe verification code is: {code}. It expires in {expiryMinutes} minute{(expiryMinutes == 1 ? string.Empty : "s")}.",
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
