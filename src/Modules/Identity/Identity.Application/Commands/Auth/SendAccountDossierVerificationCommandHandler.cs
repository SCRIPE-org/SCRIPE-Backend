using System.Globalization;
using System.Net.Mail;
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
/// Generates and emails an <see cref="OtpPurpose.EmailVerification"/> code bound to the current
/// operator or to a validated destination email during dossier identity-change flows.
/// </summary>
public sealed class SendAccountDossierVerificationCommandHandler
    : IRequestHandler<SendAccountDossierVerificationCommand, Result<OtpSendResponse>>
{
    private readonly IUserRepository _userRepository;
    private readonly IOtpService _otpService;
    private readonly IEmailSender _emailSender;
    private readonly ILocalizer _l;
    private readonly ILogger<SendAccountDossierVerificationCommandHandler> _logger;
    private readonly ICurrentUser? _currentUser;
    private readonly ISecurityPolicyService? _securityPolicyService;

    /// <summary>
    /// Initializes a new instance of the <see cref="SendAccountDossierVerificationCommandHandler"/> class.
    /// </summary>
    public SendAccountDossierVerificationCommandHandler(
        IUserRepository userRepository,
        IOtpService otpService,
        IEmailSender emailSender,
        ILocalizer localizer,
        ILogger<SendAccountDossierVerificationCommandHandler> logger,
        ICurrentUser? currentUser = null,
        ISecurityPolicyService? securityPolicyService = null
    )
    {
        _userRepository = userRepository;
        _otpService = otpService;
        _emailSender = emailSender;
        _l = localizer;
        _logger = logger;
        _currentUser = currentUser;
        _securityPolicyService = securityPolicyService;
    }

    /// <summary>
    /// Validates target email scope, checks OTP throttle limits, persists the OTP, and dispatches verification mail.
    /// </summary>
    public async Task<Result<OtpSendResponse>> Handle(
        SendAccountDossierVerificationCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser?.IsImpersonating == true)
        {
            return Error.Forbidden(
                ErrorCodes.ImpersonationWriteForbidden,
                _l["auth.impersonationWriteForbidden"]
            );
        }

        if (
            _currentUser?.Id is { } callerId
            && callerId != Guid.Empty
            && callerId != request.UserId
        )
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"]);
        }

        var user =
            await _userRepository.GetByIdTrackedIgnoreFiltersAsync(request.UserId, ct)
            ?? await _userRepository.GetByIdAsync(request.UserId, ct);
        if (user is null || user.IsDeleted || !user.IsActive)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
        }

        var isEmailMode = string.Equals(
            request.Mode?.Trim(),
            "email",
            StringComparison.OrdinalIgnoreCase
        );
        var rawTarget = string.IsNullOrWhiteSpace(request.TargetEmail)
            ? null
            : request.TargetEmail.Trim();

        if (isEmailMode && string.IsNullOrWhiteSpace(rawTarget))
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Please enter the new email address before requesting a verification code."
            );
        }

        string destinationEmail;
        if (!string.IsNullOrWhiteSpace(rawTarget))
        {
            if (
                rawTarget.Length > 200
                || !MailAddress.TryCreate(rawTarget, out var parsed)
                || !string.Equals(parsed.Address, rawTarget, StringComparison.OrdinalIgnoreCase)
            )
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Please enter a valid email address."
                );
            }

            if (!string.Equals(rawTarget, user.Email, StringComparison.OrdinalIgnoreCase))
            {
                var existing = await _userRepository.GetByEmailAsync(
                    rawTarget,
                    user.TenantId,
                    ct
                );
                if (
                    existing is not null
                    && existing.Id != user.Id
                    && existing.TenantId == user.TenantId
                )
                {
                    return Error.Conflict(
                        "Identity.EmailAlreadyExists",
                        "That email address is already registered to another operator in this workspace."
                    );
                }
            }

            destinationEmail = rawTarget.ToLowerInvariant();
        }
        else
        {
            if (string.IsNullOrWhiteSpace(user.Email))
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "No primary email address is configured on this operator account."
                );
            }

            destinationEmail = user.Email.Trim().ToLowerInvariant();
        }

        var canSend = await _otpService.CanSendOtpAsync(
            destinationEmail,
            OtpPurpose.EmailVerification,
            ct
        );
        if (!canSend.CanSend)
        {
            return new OtpSendResponse(false, canSend.Message, canSend.RetryAfterSeconds);
        }

        var code = await _otpService.GenerateOtpAsync(
            customerAccountId: null,
            userId: user.Id,
            email: destinationEmail,
            phoneNumber: null,
            purpose: OtpPurpose.EmailVerification,
            cancellationToken: ct
        );

        var policy = _securityPolicyService is not null
            ? await _securityPolicyService.GetEffectivePolicyAsync(user.TenantId, ct)
            : null;
        var expiryMinutes = Math.Max(1, policy?.Verification.OtpExpirationMinutes ?? 10);
        var expiryText = expiryMinutes.ToString(CultureInfo.InvariantCulture);

        try
        {
            await _emailSender
                .ForRole(EmailSenderRole.Auth)
                .SendTemplatedEmailAsync(
                    destinationEmail,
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
        catch (EmailDeliveryException ex)
        {
            _logger.LogError(
                ex,
                "Failed to send dossier verification OTP email for user {UserId}.",
                user.Id
            );
            return Error.Problem(
                "Email.DeliveryFailed",
                "Unable to send verification email at this time. Please try again shortly."
            );
        }

        return new OtpSendResponse(true, null, null);
    }
}
