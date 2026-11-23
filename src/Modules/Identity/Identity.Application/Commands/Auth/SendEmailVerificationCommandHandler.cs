using System.Globalization;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Emails;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for <see cref="SendEmailVerificationCommand"/>.
/// Always returns a uniform <see cref="OtpSendResponse"/> (<c>Sent = true</c>) across unknown,
/// already-verified, cooldown-suppressed, and eligible addresses to prevent account enumeration.
/// </summary>
public sealed class SendEmailVerificationCommandHandler
    : IRequestHandler<SendEmailVerificationCommand, Result<OtpSendResponse>>
{
    private readonly IOtpService _otpService;
    private readonly IEmailSender _emailSender;
    private readonly IUserRepository _userRepository;
    private readonly ISecurityPolicyService _securityPolicyService;
    private readonly ILogger<SendEmailVerificationCommandHandler>? _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="SendEmailVerificationCommandHandler"/> class.
    /// </summary>
    public SendEmailVerificationCommandHandler(
        IOtpService otpService,
        IEmailSender emailSender,
        IUserRepository userRepository,
        ILocalizer localizer,
        ISecurityPolicyService securityPolicyService,
        ILogger<SendEmailVerificationCommandHandler>? logger = null
    )
    {
        _otpService = otpService;
        _emailSender = emailSender;
        _userRepository = userRepository;
        _ = localizer;
        _securityPolicyService = securityPolicyService;
        _logger = logger;
    }

    /// <summary>
    /// Handles the send email verification operation.
    /// </summary>
    public async Task<Result<OtpSendResponse>> Handle(
        SendEmailVerificationCommand request,
        CancellationToken ct
    )
    {
        // Uniform anti-enumeration response across missing, inactive, or already-verified accounts
        var user = await _userRepository.GetByEmailAsync(request.Email, ct: ct);
        if (user is null || user.IsDeleted || !user.IsActive || user.IsEmailVerified)
        {
            return new OtpSendResponse(true, null, null);
        }

        // Enforce per-recipient OTP cooldown silently (IP rate limiter handles 429 uniformly)
        var canSend = await _otpService.CanSendOtpAsync(
            request.Email,
            OtpPurpose.EmailVerification,
            ct
        );

        if (!canSend.CanSend)
        {
            return new OtpSendResponse(true, null, null);
        }

        var code = await _otpService.GenerateOtpAsync(
            user.Id,
            null,
            request.Email,
            null,
            OtpPurpose.EmailVerification,
            ct
        );

        var policy = await _securityPolicyService.GetEffectivePolicyAsync(user.TenantId, ct);
        var expiryMinutes = Math.Max(1, policy?.Verification.OtpExpirationMinutes ?? 10);
        var expiryText = expiryMinutes.ToString(CultureInfo.InvariantCulture);

        try
        {
            await _emailSender
                .ForRole(EmailSenderRole.Auth)
                .SendTemplatedEmailAsync(
                    request.Email,
                    "EmailVerification",
                    new Dictionary<string, string>
                    {
                        { "Code", code },
                        { "UserName", user.FirstName ?? user.Username },
                        { "ExpiresInMinutes", expiryText },
                        { "ExpiryMinutes", expiryText },
                    },
                    ct
                );
        }
        catch (Exception ex)
        {
            _logger?.LogError(
                ex,
                "Failed to dispatch verification email; returning uniform response to avoid enumeration"
            );
        }

        return new OtpSendResponse(true, null, null);
    }
}
