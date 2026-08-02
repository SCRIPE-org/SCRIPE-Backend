using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Sends password reset instructions to an Admin account.
/// Supports two delivery methods:
///   - "otp"        → 6-digit OTP code sent by email (default)
///   - "magic-link" → Passwordless link sent by email
///
/// Unlike RequestPasswordResetCommandHandler, this targets the Admins table —
/// admins are separate entities from users.
///
/// When TenantId is provided (encrypted), the admin lookup is scoped to that tenant only.
/// Anti-enumeration: always returns success regardless of whether admin exists.
/// </summary>
public sealed class AdminRequestPasswordResetCommandHandler
    : IRequestHandler<AdminRequestPasswordResetCommand, Result<OtpSendResponse>>
{
    private readonly IOtpService _otpService;
    private readonly IEmailSender _emailSender;
    private readonly IAdminRepository _adminRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AdminRequestPasswordResetCommandHandler> _logger;

    public AdminRequestPasswordResetCommandHandler(
        IOtpService otpService,
        IEmailSender emailSender,
        IAdminRepository adminRepository,
        IIdEncryptionService idEncryption,
        IConfiguration configuration,
        ILogger<AdminRequestPasswordResetCommandHandler> logger
    )
    {
        _otpService = otpService;
        _emailSender = emailSender;
        _adminRepository = adminRepository;
        _idEncryption = idEncryption;
        _configuration = configuration;
        _logger = logger;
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
            tenantId = _idEncryption.TryDecrypt(request.TenantId);
            if (tenantId == Guid.Empty) tenantId = null;
        }

        // Find admin by email — bypasses global tenant filter so tenant admins are visible
        // on anonymous requests (where CurrentTenantId is null and the normal filter would hide them).
        var admin = await _adminRepository.GetByEmailForPasswordResetAsync(request.Email, tenantId, ct);
        if (admin is null)
        {
            // Anti-enumeration: always return "sent" even if no account found
            return new OtpSendResponse(true, null, null);
        }

        // Rate limiting
        var canSend = await _otpService.CanSendOtpAsync(request.Email, OtpPurpose.PasswordReset, ct);
        if (!canSend.CanSend)
        {
            return new OtpSendResponse(false, canSend.Message, canSend.RetryAfterSeconds);
        }

        var method = request.Method?.ToLowerInvariant() ?? "otp";

        if (method == "magic-link")
        {
            // Generate a single-use OTP as the "token" embedded in the magic link.
            // The link format: /reset-password?otp=CODE&email=EMAIL
            var code = await _otpService.GenerateOtpAsync(
                null,      // userId — null because this is an Admin, not a User
                admin.Id,  // adminId
                request.Email,
                null,
                OtpPurpose.PasswordReset,
                ct
            );

            // Build reset link
            var baseUrl = _configuration["App:FrontendUrl"]?.TrimEnd('/') ?? "https://admin.scripe.org";
            var encodedEmail = Uri.EscapeDataString(request.Email);
            var resetLink = $"{baseUrl}/reset-password?otp={code}&email={encodedEmail}";

            try
            {
                await _emailSender.ForRole(EmailSenderRole.Auth).SendTemplatedEmailAsync(
                    request.Email,
                    "PasswordResetMagicLink",
                    new Dictionary<string, string>
                    {
                        { "ResetLink", resetLink },
                        { "UserName", admin.FirstName ?? admin.Username },
                        { "ExpiresInMinutes", "10" }
                    },
                    ct
                );
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send admin password reset magic-link email");
            }
        }
        else
        {
            // Default: OTP code
            var code = await _otpService.GenerateOtpAsync(
                null,      // userId — null because this is an Admin, not a User
                admin.Id,  // adminId
                request.Email,
                null,
                OtpPurpose.PasswordReset,
                ct
            );

            try
            {
                await _emailSender.ForRole(EmailSenderRole.Auth).SendTemplatedEmailAsync(
                    request.Email,
                    "PasswordReset",
                    new Dictionary<string, string>
                    {
                        { "Code", code },
                        { "UserName", admin.FirstName ?? admin.Username }
                    },
                    ct
                );
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send admin password reset OTP email");
            }
        }

        return new OtpSendResponse(true, null, null);
    }
}
