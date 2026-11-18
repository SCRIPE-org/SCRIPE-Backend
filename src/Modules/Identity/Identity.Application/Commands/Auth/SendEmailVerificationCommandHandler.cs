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
/// Handler for SendEmailVerificationCommand.
/// </summary>
public sealed class SendEmailVerificationCommandHandler
    : IRequestHandler<SendEmailVerificationCommand, Result<OtpSendResponse>>
{
    private readonly IOtpService _otpService;
    private readonly IEmailSender _emailSender;
    private readonly IUserRepository _userRepository;
    private readonly ILocalizer _l;
    private readonly ILogger<SendEmailVerificationCommandHandler>? _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="SendEmailVerificationCommandHandler"/> class.
    /// </summary>
    public SendEmailVerificationCommandHandler(
        IOtpService otpService,
        IEmailSender emailSender,
        IUserRepository userRepository,
        ILocalizer localizer,
        ILogger<SendEmailVerificationCommandHandler>? logger = null
    )
    {
        _otpService = otpService;
        _emailSender = emailSender;
        _userRepository = userRepository;
        _l = localizer;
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
        // Check if user exists
        var user = await _userRepository.GetByEmailAsync(request.Email, ct: ct);
        if (user is null)
        {
            // Don't reveal whether email exists
            return new OtpSendResponse(true, null, null);
        }

        // Check if already verified
        if (user.IsEmailVerified)
        {
            return new OtpSendResponse(false, _l["verification.emailAlreadyVerified"], null);
        }

        // Check rate limiting
        var canSend = await _otpService.CanSendOtpAsync(
            request.Email,
            OtpPurpose.EmailVerification,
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
            request.Email,
            null,
            OtpPurpose.EmailVerification,
            ct
        );

        // Send email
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
                    },
                    ct
                );
        }
        catch (EmailDeliveryException ex)
        {
            _logger?.LogError(
                ex,
                "Failed to dispatch verification email via {Provider} (Status: {StatusCode})",
                ex.Provider,
                ex.StatusCode
            );
            return Error.Problem(
                "Email.DeliveryFailed",
                "Verification email could not be delivered right now. Please try again later."
            );
        }

        return new OtpSendResponse(true, null, null);
    }
}
