using System.Globalization;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Services;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for <see cref="SendEmailVerificationCommand"/>.
/// Scopes lookups to the active tenant (or prioritizes unverified accounts across tenants when unscoped)
/// and returns a uniform <see cref="OtpSendResponse"/> (<c>Sent = true</c>) to prevent enumeration.
/// </summary>
public sealed class SendEmailVerificationCommandHandler
    : IRequestHandler<SendEmailVerificationCommand, Result<OtpSendResponse>>
{
    private readonly IOtpService _otpService;
    private readonly IEmailSender _emailSender;
    private readonly ICustomerAccountRepository _customerAccountRepository;
    private readonly ISecurityPolicyService _securityPolicyService;
    private readonly ILogger<SendEmailVerificationCommandHandler>? _logger;
    private readonly ICurrentUser? _currentUser;
    private readonly IIdEncryptionService? _idEncryption;
    private readonly ITenantRepository? _tenantRepository;

    /// <summary>
    /// Initializes a new instance of the <see cref="SendEmailVerificationCommandHandler"/> class.
    /// </summary>
    public SendEmailVerificationCommandHandler(
        IOtpService otpService,
        IEmailSender emailSender,
        ICustomerAccountRepository customerAccountRepository,
        ILocalizer localizer,
        ISecurityPolicyService securityPolicyService,
        ILogger<SendEmailVerificationCommandHandler>? logger = null,
        ICurrentUser? currentUser = null,
        IIdEncryptionService? idEncryption = null,
        ITenantRepository? tenantRepository = null
    )
    {
        _otpService = otpService;
        _emailSender = emailSender;
        _customerAccountRepository = customerAccountRepository;
        _ = localizer;
        _securityPolicyService = securityPolicyService;
        _logger = logger;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _tenantRepository = tenantRepository;
    }

    /// <summary>
    /// Handles the send email verification operation.
    /// </summary>
    public async Task<Result<OtpSendResponse>> Handle(
        SendEmailVerificationCommand request,
        CancellationToken ct
    )
    {
        var (invalidScope, activeTenantId) =
            await CustomerAccountAmbientTenantResolver.ResolveAsync(
                request.TenantId,
                request.TenantCode,
                _currentUser,
                _idEncryption,
                _tenantRepository,
                ct
            );
        if (invalidScope)
        {
            return new OtpSendResponse(true, null, null);
        }

        var customerAccount = await _customerAccountRepository.GetByEmailForVerificationAsync(
            request.Email,
            activeTenantId,
            ct
        ) ?? await _customerAccountRepository.GetByEmailAsync(request.Email, activeTenantId, ct);

        if (
            customerAccount is null
            || !await CustomerAccountAmbientTenantResolver.IsEligibleForVerificationAsync(
                customerAccount,
                _tenantRepository,
                ct
            )
            || customerAccount.IsEmailVerified
        )
        {
            return new OtpSendResponse(true, null, null);
        }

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
            customerAccount.Id,
            null,
            request.Email,
            null,
            OtpPurpose.EmailVerification,
            ct
        );

        var policy = await _securityPolicyService.GetEffectivePolicyAsync(customerAccount.TenantId, ct);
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
                        { "UserName", customerAccount.FirstName ?? customerAccount.Username },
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
