using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for RequestPasswordResetCommand.
/// </summary>
public sealed class RequestPasswordResetCommandHandler
    : IRequestHandler<RequestPasswordResetCommand, Result<OtpSendResponse>>
{
    private readonly IOtpService _otpService;
    private readonly IEmailSender _emailSender;
    private readonly IUserRepository _userRepository;
    private readonly ILogger<RequestPasswordResetCommandHandler> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="RequestPasswordResetCommandHandler"/> class.
    /// </summary>
    public RequestPasswordResetCommandHandler(
        IOtpService otpService,
        IEmailSender emailSender,
        IUserRepository userRepository,
        ILogger<RequestPasswordResetCommandHandler> logger
    )
    {
        _otpService = otpService;
        _emailSender = emailSender;
        _userRepository = userRepository;
        _logger = logger;
    }

    /// <summary>
    /// Handles the request password reset operation.
    /// </summary>
    public async Task<Result<OtpSendResponse>> Handle(
        RequestPasswordResetCommand request,
        CancellationToken ct
    )
    {
        // Check if user exists (but don't reveal this to prevent enumeration)
        var user = await _userRepository.GetByEmailAsync(request.Email, ct: ct);
        if (user is null)
        {
            // Return success to prevent email enumeration attacks
            return new OtpSendResponse(true, null, null);
        }

        // Check rate limiting
        var canSend = await _otpService.CanSendOtpAsync(
            request.Email,
            OtpPurpose.PasswordReset,
            ct
        );

        if (!canSend.CanSend)
        {
            // Return identical 202 response to prevent account-existence timing/status oracle
            return new OtpSendResponse(true, null, null);
        }

        // Generate OTP
        var code = await _otpService.GenerateOtpAsync(
            user.Id,
            null,
            request.Email,
            null,
            OtpPurpose.PasswordReset,
            ct
        );

        try
        {
            await _emailSender
                .ForRole(EmailSenderRole.Auth)
                .SendTemplatedEmailAsync(
                    request.Email,
                    "PasswordReset",
                    new Dictionary<string, string>
                    {
                        { "Code", code },
                        { "UserName", user.FirstName ?? user.Username },
                    },
                    ct
                );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send password reset email");
            // OTP is already persisted — the caller always receives success
            // to prevent leaking whether an account with this email exists.
        }

        return new OtpSendResponse(true, null, null);
    }
}
