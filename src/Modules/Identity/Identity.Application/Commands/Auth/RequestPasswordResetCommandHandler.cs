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
/// Initiates a user password reset via email OTP using normalized email lookups, active/activated
/// eligibility filtering, dynamic <see cref="ISecurityPolicyService"/> expiration metadata, and a
/// uniform 202 Accepted response to prevent enumeration or rate-limit status oracles.
/// </summary>
public sealed class RequestPasswordResetCommandHandler
    : IRequestHandler<RequestPasswordResetCommand, Result<OtpSendResponse>>
{
    private static readonly OtpSendResponse UniformAcceptedResponse = new(true, null, null);

    private readonly IOtpService _otpService;
    private readonly IEmailSender _emailSender;
    private readonly IUserRepository _userRepository;
    private readonly ISecurityPolicyService _securityPolicyService;
    private readonly ILogger<RequestPasswordResetCommandHandler> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="RequestPasswordResetCommandHandler"/> class.
    /// </summary>
    public RequestPasswordResetCommandHandler(
        IOtpService otpService,
        IEmailSender emailSender,
        IUserRepository userRepository,
        ISecurityPolicyService securityPolicyService,
        ILogger<RequestPasswordResetCommandHandler> logger
    )
    {
        _otpService = otpService;
        _emailSender = emailSender;
        _userRepository = userRepository;
        _securityPolicyService = securityPolicyService;
        _logger = logger;
    }

    /// <summary>
    /// Handles <see cref="RequestPasswordResetCommand"/>.
    /// </summary>
    public async Task<Result<OtpSendResponse>> Handle(
        RequestPasswordResetCommand request,
        CancellationToken ct
    )
    {
        var normalizedEmail = PasswordRecoveryHelpers.NormalizeEmail(request.Email);
        var user = await _userRepository.GetByEmailForPasswordResetAsync(
            normalizedEmail,
            tenantId: null,
            ct
        );
        if (user is null || !PasswordRecoveryHelpers.IsEligibleUser(user))
        {
            return UniformAcceptedResponse;
        }

        var canSend = await _otpService.CanSendOtpAsync(
            normalizedEmail,
            OtpPurpose.PasswordReset,
            ct
        );
        if (canSend is { CanSend: false })
        {
            return UniformAcceptedResponse;
        }

        var policy = await _securityPolicyService.GetEffectivePolicyAsync(user.TenantId, ct);
        var ttlMinutes = Math.Max(1, policy.Verification.PasswordResetExpirationMinutes);

        var code = await _otpService.GenerateOtpAsync(
            user.Id,
            null,
            normalizedEmail,
            null,
            OtpPurpose.PasswordReset,
            ct
        );

        try
        {
            await _emailSender
                .ForRole(EmailSenderRole.Auth)
                .SendTemplatedEmailAsync(
                    normalizedEmail,
                    "PasswordReset",
                    new Dictionary<string, string>
                    {
                        { "Code", code },
                        { "UserName", user.FirstName ?? user.Username },
                        { "ExpiresInMinutes", ttlMinutes.ToString() },
                    },
                    ct
                );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send user password reset email");
        }

        return UniformAcceptedResponse;
    }
}
