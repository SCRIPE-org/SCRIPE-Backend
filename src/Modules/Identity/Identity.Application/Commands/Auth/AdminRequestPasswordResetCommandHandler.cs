using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Sends a password reset OTP email to an Admin account.
/// Unlike RequestPasswordResetCommandHandler, this targets the Admins table —
/// admins are separate entities from users.
///
/// When TenantId is provided (encrypted), the admin lookup is scoped to that tenant only.
/// This prevents the platform super admin from getting a reset email intended for a tenant admin
/// who shares the same email address.
/// </summary>
public sealed class AdminRequestPasswordResetCommandHandler
    : ICommandHandler<AdminRequestPasswordResetCommand, OtpSendResponse>
{
    private readonly IOtpService _otpService;
    private readonly IEmailSender _emailSender;
    private readonly IAdminRepository _adminRepository;
    private readonly IIdEncryptionService _idEncryption;

    public AdminRequestPasswordResetCommandHandler(
        IOtpService otpService,
        IEmailSender emailSender,
        IAdminRepository adminRepository,
        IIdEncryptionService idEncryption
    )
    {
        _otpService = otpService;
        _emailSender = emailSender;
        _adminRepository = adminRepository;
        _idEncryption = idEncryption;
    }

    public async Task<Result<OtpSendResponse>> Handle(
        AdminRequestPasswordResetCommand request,
        CancellationToken ct
    )
    {
        // Resolve tenant scope — decrypt the encrypted tenantId if provided
        Guid? tenantId = null;
        if (!string.IsNullOrWhiteSpace(request.TenantId))
        {
            tenantId = _idEncryption.Decrypt(request.TenantId);
            if (tenantId == Guid.Empty) tenantId = null;
        }

        // Find admin by email — scoped to tenant if provided.
        // Don't reveal whether admin exists (prevents enumeration).
        var admin = await _adminRepository.GetByEmailAsync(request.Email, tenantId, ct);
        if (admin is null)
        {
            // Return success to prevent email enumeration attacks
            return new OtpSendResponse(true, null, null);
        }

        // Rate limiting
        var canSend = await _otpService.CanSendOtpAsync(request.Email, OtpPurpose.PasswordReset, ct);
        if (!canSend.CanSend)
        {
            return new OtpSendResponse(false, canSend.Message, canSend.RetryAfterSeconds);
        }

        // Generate OTP — admin.Id is the entity ID
        var code = await _otpService.GenerateOtpAsync(
            admin.Id,
            null,
            request.Email,
            null,
            OtpPurpose.PasswordReset,
            ct
        );

        // Send email with reset code
        await _emailSender.SendTemplatedEmailAsync(
            request.Email,
            "PasswordReset",
            new Dictionary<string, string>
            {
                { "Code", code },
                { "UserName", admin.FirstName ?? admin.Username },
            },
            ct
        );

        return new OtpSendResponse(true, null, null);
    }
}
