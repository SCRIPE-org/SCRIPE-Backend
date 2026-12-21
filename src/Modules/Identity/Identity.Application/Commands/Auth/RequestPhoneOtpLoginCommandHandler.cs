using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using AdminEntity = Identity.Domain.Entities.Admin;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for RequestPhoneOtpLoginCommand.
/// Resolves the admin by identifier, sends a 6-digit OTP to their registered phone.
///
/// Enumeration-safe: the response is IDENTICAL (<c>Sent = true</c>, no masked phone, fixed
/// <see cref="RetryAfterSeconds"/>, no error text) whether the account exists, has a phone, is
/// locked/inactive, is rate-limited, whether the supplied tenant id is valid, or whether the SMS
/// really went out. Real throttling is enforced silently by <see cref="IOtpService.CanSendOtpAsync"/>
/// (per mailbox) on top of the per-IP <c>phone-otp-send</c> rate-limit policy on the endpoint.
///
/// Workspace resolution mirrors <see cref="VerifyPhoneOtpLoginCommandHandler"/>: with a tenant id the
/// admin of that workspace is used; without one all workspaces are searched, and an identifier that
/// matches different people (different OTP mailboxes) is refused so the caller must pick a tenant.
/// </summary>
public sealed class RequestPhoneOtpLoginCommandHandler
    : IRequestHandler<RequestPhoneOtpLoginCommand, Result<PhoneOtpRequestResponse>>
{
    /// <summary>Constant client-side resend delay returned for every request (never leaks throttling state).</summary>
    public const int RetryAfterSeconds = 60;

    private static readonly PhoneOtpRequestResponse UniformResponse = new(
        Sent: true,
        MaskedPhone: null,
        RetryAfterSeconds: RetryAfterSeconds,
        Error: null
    );

    private readonly IAdminRepository _adminRepository;
    private readonly IOtpService _otpService;
    private readonly ISmsSender _smsSender;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ISecurityPolicyService _securityPolicyService;
    private readonly ILogger<RequestPhoneOtpLoginCommandHandler> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="RequestPhoneOtpLoginCommandHandler"/> class.
    /// </summary>
    public RequestPhoneOtpLoginCommandHandler(
        IAdminRepository adminRepository,
        IOtpService otpService,
        ISmsSender smsSender,
        IIdEncryptionService idEncryption,
        ISecurityPolicyService securityPolicyService,
        ILogger<RequestPhoneOtpLoginCommandHandler> logger
    )
    {
        _adminRepository = adminRepository;
        _otpService = otpService;
        _smsSender = smsSender;
        _idEncryption = idEncryption;
        _securityPolicyService = securityPolicyService;
        _logger = logger;
    }

    /// <summary>
    /// Handles the request phone otp login operation.
    /// </summary>
    public async Task<Result<PhoneOtpRequestResponse>> Handle(
        RequestPhoneOtpLoginCommand request,
        CancellationToken ct
    )
    {
        var identifier = request.Identifier.Trim();

        var admin = await ResolveEligibleAdminAsync(identifier, request.TenantId, ct);

        // Enumeration-safe: don't reveal if account doesn't exist / can't receive an OTP
        if (admin is null)
        {
            _logger.LogWarning(
                "Phone OTP requested for unknown/ineligible identifier or admin without phone: {IdentifierHash}",
                identifier.GetHashCode()
            );
            return UniformResponse;
        }

        // Rate-limit check (silent — never differs from the success response)
        var canSend = await _otpService.CanSendOtpAsync(admin.Email, OtpPurpose.PhoneOtpLogin, ct);
        if (!canSend.CanSend)
        {
            _logger.LogWarning("Phone OTP resend throttled for admin {AdminId}", admin.Id);
            return UniformResponse;
        }

        // Generate 6-digit OTP (the service invalidates/supersedes earlier codes for the mailbox)
        var code = await _otpService.GenerateOtpAsync(
            customerAccountId: null,
            adminId: admin.Id,
            email: admin.Email,
            phoneNumber: admin.PhoneNumber,
            purpose: OtpPurpose.PhoneOtpLogin,
            cancellationToken: ct
        );

        // Send SMS using effective OTP expiration minutes
        var policy = await _securityPolicyService.GetEffectivePolicyAsync(admin.TenantId, ct);
        var expiryMinutes = Math.Max(1, policy?.Verification.OtpExpirationMinutes ?? 10);
        try
        {
            await _smsSender.SendSmsAsync(
                admin.PhoneNumber!,
                $"Your Scripe login code is: {code}. It expires in {expiryMinutes} minute{(expiryMinutes == 1 ? string.Empty : "s")}.",
                ct
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send phone OTP SMS");
            // Don't leak delivery failure — return success anyway
        }

        _logger.LogInformation("Phone OTP login code sent for admin {AdminId}", admin.Id);

        return UniformResponse;
    }

    /// <summary>
    /// Resolves the single admin that may receive a login OTP, or <c>null</c> when none/ambiguous.
    /// </summary>
    private async Task<AdminEntity?> ResolveEligibleAdminAsync(
        string identifier,
        string? encryptedTenantId,
        CancellationToken ct
    )
    {
        IReadOnlyList<AdminEntity> candidates;

        if (!string.IsNullOrWhiteSpace(encryptedTenantId))
        {
            // Tenant-scoped: an undecryptable value matches nothing (never widened to platform).
            var decrypted = _idEncryption.TryDecrypt(encryptedTenantId);
            if (decrypted is null)
                return null;

            Guid? tenantId = decrypted == Guid.Empty ? null : decrypted;
            var single = await _adminRepository.GetByIdentifierForLoginAsync(
                identifier,
                tenantId,
                ct
            );
            candidates = single is null ? [] : [single];
        }
        else
        {
            candidates = await _adminRepository.FindByIdentifierAcrossTenantsAsync(identifier, ct);
        }

        var now = DateTime.UtcNow;
        var eligible = candidates
            .Where(a =>
                a.IsActive
                && a.IsAccountActivated
                && !string.IsNullOrWhiteSpace(a.PhoneNumber)
                && (a.Tenant is null || (a.Tenant.IsActive && !a.Tenant.IsSuspended))
                && !(a.LockoutEnd.HasValue && a.LockoutEnd > now)
            )
            .ToList();

        // OTPs are keyed by e-mail: several workspaces of ONE person share it; different people don't.
        if (
            eligible
                .Select(a => a.Email.Trim().ToLowerInvariant())
                .Distinct(StringComparer.Ordinal)
                .Count() != 1
        )
            return null;

        return eligible[0];
    }
}
