using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Services;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Initiates a customer account password reset via email OTP using normalized email lookups, active/activated
/// eligibility filtering, tenant-scoped resolution, dynamic <see cref="ISecurityPolicyService"/>
/// expiration metadata, and a uniform 202 Accepted response to prevent enumeration or status oracles.
/// </summary>
public sealed class RequestPasswordResetCommandHandler
    : IRequestHandler<RequestPasswordResetCommand, Result<OtpSendResponse>>
{
    private static readonly OtpSendResponse UniformAcceptedResponse = new(true, null, null);

    private readonly IOtpService _otpService;
    private readonly IEmailSender _emailSender;
    private readonly ICustomerAccountRepository _customerAccountRepository;
    private readonly ISecurityPolicyService _securityPolicyService;
    private readonly ILogger<RequestPasswordResetCommandHandler> _logger;
    private readonly ICurrentUser? _currentUser;
    private readonly IIdEncryptionService? _idEncryption;
    private readonly ITenantRepository? _tenantRepository;

    /// <summary>
    /// Initializes a new instance of the <see cref="RequestPasswordResetCommandHandler"/> class.
    /// </summary>
    public RequestPasswordResetCommandHandler(
        IOtpService otpService,
        IEmailSender emailSender,
        ICustomerAccountRepository customerAccountRepository,
        ISecurityPolicyService securityPolicyService,
        ILogger<RequestPasswordResetCommandHandler> logger,
        ICurrentUser? currentUser = null,
        IIdEncryptionService? idEncryption = null,
        ITenantRepository? tenantRepository = null
    )
    {
        _otpService = otpService;
        _emailSender = emailSender;
        _customerAccountRepository = customerAccountRepository;
        _securityPolicyService = securityPolicyService;
        _logger = logger;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _tenantRepository = tenantRepository;
    }

    /// <summary>
    /// Handles <see cref="RequestPasswordResetCommand"/>.
    /// </summary>
    public async Task<Result<OtpSendResponse>> Handle(
        RequestPasswordResetCommand request,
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
            return UniformAcceptedResponse;
        }

        var normalizedEmail = PasswordRecoveryHelpers.NormalizeEmail(request.Email);
        var customerAccount = await _customerAccountRepository.GetByEmailForPasswordResetAsync(
            normalizedEmail,
            activeTenantId,
            ct
        );
        if (
            customerAccount is null
            || !PasswordRecoveryHelpers.IsEligibleCustomerAccount(customerAccount)
            || !await CustomerAccountAmbientTenantResolver.IsEligibleForVerificationAsync(
                customerAccount,
                _tenantRepository,
                ct
            )
        )
        {
            return UniformAcceptedResponse;
        }

        if (
            await TenantSsoPolicyHelper.IsSsoOnlyTenantAsync(
                customerAccount.Tenant,
                customerAccount.TenantId,
                _securityPolicyService,
                _tenantRepository,
                ct
            )
        )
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

        var policy = await _securityPolicyService.GetEffectivePolicyAsync(customerAccount.TenantId, ct);
        var ttlMinutes = Math.Max(1, policy.Verification.PasswordResetExpirationMinutes);

        var code = await _otpService.GenerateOtpAsync(
            customerAccount.Id,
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
                        { "UserName", customerAccount.FirstName ?? customerAccount.Username },
                        { "ExpiresInMinutes", ttlMinutes.ToString() },
                    },
                    ct
                );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send customer account password reset email");
        }

        return UniformAcceptedResponse;
    }
}
