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
/// Handler for <see cref="SendPhoneVerificationCommand"/>.
/// Scopes lookups to the active tenant (or prioritizes unverified accounts across tenants when unscoped)
/// and returns a uniform <see cref="OtpSendResponse"/> (<c>Sent = true</c>) to prevent enumeration.
/// </summary>
public sealed class SendPhoneVerificationCommandHandler
    : IRequestHandler<SendPhoneVerificationCommand, Result<OtpSendResponse>>
{
    private readonly IOtpService _otpService;
    private readonly ISmsSender _smsSender;
    private readonly ICustomerAccountRepository _customerAccountRepository;
    private readonly ISecurityPolicyService _securityPolicyService;
    private readonly ILogger<SendPhoneVerificationCommandHandler>? _logger;
    private readonly ICurrentUser? _currentUser;
    private readonly IIdEncryptionService? _idEncryption;
    private readonly ITenantRepository? _tenantRepository;

    /// <summary>
    /// Initializes a new instance of the <see cref="SendPhoneVerificationCommandHandler"/> class.
    /// </summary>
    public SendPhoneVerificationCommandHandler(
        IOtpService otpService,
        ISmsSender smsSender,
        ICustomerAccountRepository customerAccountRepository,
        ILocalizer localizer,
        ISecurityPolicyService securityPolicyService,
        ILogger<SendPhoneVerificationCommandHandler>? logger = null,
        ICurrentUser? currentUser = null,
        IIdEncryptionService? idEncryption = null,
        ITenantRepository? tenantRepository = null
    )
    {
        _otpService = otpService;
        _smsSender = smsSender;
        _customerAccountRepository = customerAccountRepository;
        _ = localizer;
        _securityPolicyService = securityPolicyService;
        _logger = logger;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _tenantRepository = tenantRepository;
    }

    /// <summary>
    /// Handles the send phone verification operation.
    /// </summary>
    public async Task<Result<OtpSendResponse>> Handle(
        SendPhoneVerificationCommand request,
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

        var phoneNumber = request.PhoneNumber.Trim();
        var customerAccount = await _customerAccountRepository.GetByPhoneForVerificationAsync(
            phoneNumber,
            activeTenantId,
            ct
        ) ?? await _customerAccountRepository.GetByPhoneNumberAsync(phoneNumber, ct);

        if (
            activeTenantId.HasValue
            && customerAccount is not null
            && customerAccount.TenantId != activeTenantId.Value
        )
        {
            customerAccount = null;
        }

        if (
            customerAccount is null
            || !await CustomerAccountAmbientTenantResolver.IsEligibleForVerificationAsync(
                customerAccount,
                _tenantRepository,
                ct
            )
            || customerAccount.IsPhoneVerified
        )
        {
            return new OtpSendResponse(true, null, null);
        }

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
            customerAccount.Id,
            null,
            phoneNumber,
            phoneNumber,
            OtpPurpose.PhoneVerification,
            ct
        );

        var policy = await _securityPolicyService.GetEffectivePolicyAsync(customerAccount.TenantId, ct);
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
