using System.Security.Cryptography;
using System.Text;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Verifies an OTP code during admin password reset and returns the list of
/// workspaces associated with the email.
///
/// This is the intermediate step between "request reset" and "reset password":
///   1. AdminRequestPasswordResetCommand → send OTP
///   2. AdminVerifyResetOtpCommand       → verify OTP + return workspace list (THIS handler)
///   3. AdminResetPasswordWithOtpCommand → reset password for chosen workspace
///
/// Multi-workspace logic:
///   - If email belongs to one workspace → returns [that workspace]
///   - If email belongs to multiple workspaces → returns all, frontend shows picker
///   - The chosen workspace's tenantId is passed in step 3 to scope the reset
///
/// Security:
///   - OTP must be valid (not expired, not already used)
///   - Returns generic failure on invalid OTP (no enumeration)
///   - Does NOT invalidate the OTP yet — that happens in step 3
/// </summary>
public sealed class AdminVerifyResetOtpCommandHandler
    : IRequestHandler<AdminVerifyResetOtpCommand, Result<AdminVerifyOtpResponse>>
{
    private readonly IOtpService _otpService;
    private readonly IAdminRepository _adminRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="AdminVerifyResetOtpCommandHandler"/> class.
    /// </summary>
    public AdminVerifyResetOtpCommandHandler(
        IOtpService otpService,
        IAdminRepository adminRepository,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _otpService = otpService;
        _adminRepository = adminRepository;
        _idEncryption = idEncryption;
        _l = localizer;
    }

    /// <summary>
    /// Handles the admin verify reset otp operation.
    /// </summary>
    public async Task<Result<AdminVerifyOtpResponse>> Handle(
        AdminVerifyResetOtpCommand request,
        CancellationToken ct
    )
    {
        // request.Code carries either credential AdminRequestPasswordResetCommandHandler issued:
        //   - "otp" method        → the shared 6-digit numeric OtpPurpose.PasswordReset code.
        //   - "magic-link" method → a 43-char URL-safe base64 token, whose SHA256 hash is stored
        //     on Admin.PasswordResetTokenHash. There is no OtpCode row for this method, so the
        //     shared OTP peek below always fails it — branch on shape first (OTP codes are always
        //     short and all-digit; the token never is), mirroring
        //     AdminResetPasswordWithOtpCommandHandler's identical branch.
        var looksLikeToken = request.Code.Length > 12 || !request.Code.All(char.IsDigit);

        // Find all admin records with this email across all tenants
        var admins = await _adminRepository.FindByEmailAcrossTenantsAsync(request.Email, ct);

        if (looksLikeToken)
        {
            var tokenHash = Convert.ToHexString(
                SHA256.HashData(Encoding.UTF8.GetBytes(request.Code))
            );
            var now = DateTime.UtcNow;
            // Peek only — do not clear the token here. It is consumed in step 3
            // (AdminResetPasswordWithOtpCommand), same contract the OTP path already has.
            var hasValidToken = admins.Any(a =>
                a.PasswordResetTokenHash == tokenHash
                && a.PasswordResetTokenExpiry.HasValue
                && a.PasswordResetTokenExpiry.Value > now
            );

            if (!hasValidToken)
            {
                return Result.Failure<AdminVerifyOtpResponse>(
                    Error.Validation(ErrorCodes.OtpInvalidOrExpired, _l["otp.invalidOrExpired"])
                );
            }
        }
        else
        {
            // Peek at OTP validity WITHOUT consuming it.
            // The OTP is consumed in the final AdminResetPasswordWithOtpCommand step.
            var otpResult = await _otpService.PeekOtpAsync(
                request.Email,
                request.Code,
                OtpPurpose.PasswordReset,
                ct
            );

            if (!otpResult.IsValid)
            {
                return Result.Failure<AdminVerifyOtpResponse>(
                    Error.Validation(ErrorCodes.OtpInvalidOrExpired, _l["otp.invalidOrExpired"])
                );
            }
        }

        if (admins.Count == 0)
        {
            // Anti-enumeration: still return "valid" but with empty workspaces
            return Result.Success<AdminVerifyOtpResponse>(new AdminVerifyOtpResponse(true, null));
        }

        // Build workspace list — same shape as login workspace picker
        var workspaces = admins
            .Select(admin => new WorkspaceChoiceDto(
                TenantId: admin.TenantId.HasValue
                    ? _idEncryption.Encrypt(admin.TenantId.Value)
                    : _idEncryption.Encrypt(Guid.Empty),
                TenantCode: admin.Tenant?.Code ?? "platform",
                TenantName: admin.Tenant?.Name ?? "Platform Admin",
                LogoUrl: admin.Tenant?.Settings?.LogoUrl ?? null,
                IsPlatformAdmin: !admin.TenantId.HasValue,
                IsActivated: admin.IsAccountActivated,
                IsDisabled: false,
                DisabledReason: null
            ))
            .ToList();

        return Result.Success<AdminVerifyOtpResponse>(new AdminVerifyOtpResponse(true, workspaces));
    }
}
