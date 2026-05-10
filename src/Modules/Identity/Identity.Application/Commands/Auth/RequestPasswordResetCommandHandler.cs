using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for RequestPasswordResetCommand.
/// </summary>
public sealed class RequestPasswordResetCommandHandler
    : ICommandHandler<RequestPasswordResetCommand, OtpSendResponse>
{
    private readonly IOtpService _otpService;
    private readonly IEmailSender _emailSender;
    private readonly IUserRepository _userRepository;

    public RequestPasswordResetCommandHandler(
        IOtpService otpService,
        IEmailSender emailSender,
        IUserRepository userRepository
    )
    {
        _otpService = otpService;
        _emailSender = emailSender;
        _userRepository = userRepository;
    }

    public async Task<Result<OtpSendResponse>> Handle(
        RequestPasswordResetCommand request,
        CancellationToken ct
    )
    {
        // Check if user exists (but don't reveal this to prevent enumeration)
        var user = await _userRepository.GetByEmailAsync(request.Email, ct);
        if (user is null)
        {
            // Return success to prevent email enumeration attacks
            return new OtpSendResponse(true, null, null);
        }

        // Check rate limiting
        var canSend = await _otpService.CanSendOtpAsync(request.Email, OtpPurpose.PasswordReset, ct);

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
            OtpPurpose.PasswordReset,
            ct
        );

        // Send email
        await _emailSender.SendTemplatedEmailAsync(
            request.Email,
            "PasswordReset",
            new Dictionary<string, string>
            {
                { "Code", code },
                { "UserName", user.FirstName ?? user.Username },
            },
            ct
        );

        return new OtpSendResponse(true, null, null);
    }
}
