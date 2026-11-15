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
/// Handler for RequestPhoneOtpLoginCommand.
/// Resolves admin by identifier, sends a 6-digit OTP to their registered phone.
/// Enumeration-safe: always returns success regardless of whether the account/phone exists.
/// </summary>
public sealed class RequestPhoneOtpLoginCommandHandler
    : IRequestHandler<RequestPhoneOtpLoginCommand, Result<PhoneOtpRequestResponse>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IOtpService _otpService;
    private readonly ISmsSender _smsSender;
    private readonly ILogger<RequestPhoneOtpLoginCommandHandler> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="RequestPhoneOtpLoginCommandHandler"/> class.
    /// </summary>
    public RequestPhoneOtpLoginCommandHandler(
        IAdminRepository adminRepository,
        IOtpService otpService,
        ISmsSender smsSender,
        ILogger<RequestPhoneOtpLoginCommandHandler> logger
    )
    {
        _adminRepository = adminRepository;
        _otpService = otpService;
        _smsSender = smsSender;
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

        // Resolve admin by email or username
        var admin = await ResolveAdminAsync(identifier, request.TenantId, ct);

        // Enumeration-safe: don't reveal if account doesn't exist
        if (admin is null || string.IsNullOrWhiteSpace(admin.PhoneNumber))
        {
            _logger.LogWarning(
                "Phone OTP requested for unknown identifier or admin without phone: {IdentifierHash}",
                identifier.GetHashCode()
            );

            // Return success with generic masked phone
            return new PhoneOtpRequestResponse(
                Sent: true,
                MaskedPhone: null,
                RetryAfterSeconds: 60,
                Error: null
            );
        }

        // Rate-limit check
        var canSend = await _otpService.CanSendOtpAsync(admin.Email, OtpPurpose.PhoneOtpLogin, ct);

        if (!canSend.CanSend)
        {
            return new PhoneOtpRequestResponse(
                Sent: false,
                MaskedPhone: MaskPhoneNumber(admin.PhoneNumber),
                RetryAfterSeconds: canSend.RetryAfterSeconds,
                Error: canSend.Message
            );
        }

        // Generate 6-digit OTP
        var code = await _otpService.GenerateOtpAsync(
            userId: null,
            adminId: admin.Id,
            email: admin.Email,
            phoneNumber: admin.PhoneNumber,
            purpose: OtpPurpose.PhoneOtpLogin,
            cancellationToken: ct
        );

        // Send SMS
        try
        {
            await _smsSender.SendSmsAsync(
                admin.PhoneNumber,
                $"Your Scripe login code is: {code}. It expires in 5 minutes.",
                ct
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send phone OTP SMS");
            // Don't leak delivery failure — return success anyway
        }

        _logger.LogInformation("Phone OTP login code sent for admin {AdminId}", admin.Id);

        return new PhoneOtpRequestResponse(
            Sent: true,
            MaskedPhone: MaskPhoneNumber(admin.PhoneNumber),
            RetryAfterSeconds: 60,
            Error: null
        );
    }

    /// <summary>
    /// Resolve admin by identifier (email or username), optionally scoped to a tenant.
    /// Follows the same discovery pattern as AdminLoginCommandHandler.
    /// </summary>
    private async Task<Identity.Domain.Entities.Admin?> ResolveAdminAsync(
        string identifier,
        string? tenantId,
        CancellationToken ct
    )
    {
        Guid? tid = null;
        if (!string.IsNullOrEmpty(tenantId) && Guid.TryParse(tenantId, out var parsed))
        {
            tid = parsed;
        }

        // Use the same resolution method as the main login flow
        return await _adminRepository.GetByIdentifierForLoginAsync(identifier, tid, ct);
    }

    /// <summary>
    /// Mask a phone number for display: "••••1234"
    /// </summary>
    private static string MaskPhoneNumber(string phone)
    {
        if (phone.Length <= 4)
            return "••••";
        return "••••" + phone[^4..];
    }
}
