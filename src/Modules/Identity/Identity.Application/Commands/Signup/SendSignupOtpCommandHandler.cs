using System.Globalization;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Emails;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Signup;

/// <summary>
/// Handler for SendSignupOtpCommand.
/// Generates and sends a 6-digit OTP to the provided email for signup verification.
/// Always returns success (enumeration-safe — never reveals if email exists as an account).
/// </summary>
public sealed class SendSignupOtpCommandHandler
    : IRequestHandler<SendSignupOtpCommand, Result<OtpSendResponse>>
{
    private readonly IOtpService _otpService;
    private readonly IEmailSender _emailSender;
    private readonly ILogger<SendSignupOtpCommandHandler> _logger;
    private readonly ISecurityPolicyService? _securityPolicyService;

    /// <summary>
    /// Initializes a new instance of the <see cref="SendSignupOtpCommandHandler"/> class.
    /// </summary>
    public SendSignupOtpCommandHandler(
        IOtpService otpService,
        IEmailSender emailSender,
        ILogger<SendSignupOtpCommandHandler> logger,
        ISecurityPolicyService? securityPolicyService = null
    )
    {
        _otpService = otpService;
        _emailSender = emailSender;
        _logger = logger;
        _securityPolicyService = securityPolicyService;
    }

    /// <summary>
    /// Handles the send signup otp operation.
    /// </summary>
    public async Task<Result<OtpSendResponse>> Handle(
        SendSignupOtpCommand request,
        CancellationToken ct
    )
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var maskedEmail = LogPiiMasker.MaskEmail(email);

        // Rate-limit check: 3 per 15 minutes per email
        var canSend = await _otpService.CanSendOtpAsync(
            email,
            OtpPurpose.SignupEmailVerification,
            ct
        );

        if (!canSend.CanSend)
        {
            // Return identical response shape as a fresh OTP dispatch so callers cannot infer
            // whether an email address already has a pending signup or cooldown window.
            _logger.LogWarning(
                "Signup OTP rate limit hit for {MaskedEmail}",
                maskedEmail
            );
            return new OtpSendResponse(true, null, null);
        }

        // Generate 6-digit OTP
        var code = await _otpService.GenerateOtpAsync(
            userId: null,
            adminId: null,
            email: email,
            phoneNumber: null,
            purpose: OtpPurpose.SignupEmailVerification,
            cancellationToken: ct
        );

        var policy =
            _securityPolicyService is not null
                ? await _securityPolicyService.GetEffectivePolicyAsync(null, ct)
                : null;
        var expiryMinutes = Math.Max(1, policy?.Verification.OtpExpirationMinutes ?? 10);
        var expiryText = expiryMinutes.ToString(CultureInfo.InvariantCulture);

        try
        {
            await _emailSender
                .ForRole(EmailSenderRole.Auth)
                .SendTemplatedEmailAsync(
                    email,
                    "SignupVerification",
                    new Dictionary<string, string>
                    {
                        { "Code", code },
                        { "UserName", email },
                        { "ExpiresInMinutes", expiryText },
                        { "ExpiryMinutes", expiryText },
                    },
                    ct
                );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send signup OTP email");
        }

        _logger.LogInformation("Signup OTP sent for {MaskedEmail}", maskedEmail);

        // Always return success (enumeration-safe)
        return new OtpSendResponse(true, null, null);
    }
}
