using System.Security.Cryptography;
using System.Text;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Resets an Admin account password using an OTP code.
///
/// IMPORTANT: This handler targets the Admins table (via IAdminRepository).
/// The original ResetPasswordWithOtpCommandHandler targets IUserRepository
/// and will NOT work for admin accounts — they are stored in separate tables.
///
/// When TenantId is provided (encrypted), the admin lookup is scoped to that tenant only.
/// This prevents a platform super admin from having their password reset when a tenant admin
/// with the same email requests a reset from a tenant login page.
/// </summary>
public sealed class AdminResetPasswordWithOtpCommandHandler
    : IRequestHandler<AdminResetPasswordWithOtpCommand, Result>
{
    private readonly IOtpService _otpService;
    private readonly IAdminRepository _adminRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IAccountRevocationCache _revocationCache;
    private readonly IAuditHubSubscriptionRegistry _auditHubSubscriptions;
    private readonly IEmailSender _emailSender;
    private readonly ILogger<AdminResetPasswordWithOtpCommandHandler> _logger;
    private readonly ILocalizer _l;
    private readonly ITenantPasswordValidator? _passwordValidator;

    /// <summary>
    /// Initializes a new instance of the <see cref="AdminResetPasswordWithOtpCommandHandler"/> class.
    /// </summary>
    public AdminResetPasswordWithOtpCommandHandler(
        IOtpService otpService,
        IAdminRepository adminRepository,
        IPasswordHasher passwordHasher,
        IIdentityUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        IRefreshTokenRepository refreshTokenRepository,
        IAccountRevocationCache revocationCache,
        IAuditHubSubscriptionRegistry auditHubSubscriptions,
        IEmailSender emailSender,
        ILogger<AdminResetPasswordWithOtpCommandHandler> logger,
        ILocalizer localizer,
        ITenantPasswordValidator? passwordValidator = null
    )
    {
        _otpService = otpService;
        _adminRepository = adminRepository;
        _passwordHasher = passwordHasher;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _refreshTokenRepository = refreshTokenRepository;
        _revocationCache = revocationCache;
        _auditHubSubscriptions = auditHubSubscriptions;
        _emailSender = emailSender;
        _logger = logger;
        _l = localizer;
        _passwordValidator = passwordValidator;
    }

    /// <summary>
    /// Handles the admin reset password with otp operation.
    /// </summary>
    public async Task<Result> Handle(AdminResetPasswordWithOtpCommand request, CancellationToken ct)
    {
        // AdminResetPasswordWithOtpCommand.Code carries either credential, depending on which
        // delivery method AdminRequestPasswordResetCommandHandler used:
        //   - "otp" method        → the shared 6-digit numeric OtpPurpose.PasswordReset code.
        //   - "magic-link" method → a 43-char URL-safe base64 token (32 random bytes), whose
        //     SHA256 hash is stored on Admin.PasswordResetTokenHash (see that handler).
        // The command carries either credential on the same Code property, branching on shape
        // (OTP codes are always short and all-digit; the magic-link token never is).
        var looksLikeToken = request.Code.Length > 12 || !request.Code.All(char.IsDigit);

        // Load ALL admin records for this email across all tenants (tracked — bypasses tenant filter).
        var allAdmins = await _adminRepository.GetAllByEmailForPasswordResetAsync(
            request.Email,
            ct
        );

        Domain.Entities.Admin? tokenAdmin = null;

        if (looksLikeToken)
        {
            var tokenHash = Convert.ToHexString(
                SHA256.HashData(Encoding.UTF8.GetBytes(request.Code))
            );
            var now = DateTime.UtcNow;
            tokenAdmin = allAdmins.FirstOrDefault(a =>
                a.PasswordResetTokenHash == tokenHash
                && a.PasswordResetTokenExpiry.HasValue
                && a.PasswordResetTokenExpiry.Value > now
            );

            if (tokenAdmin is null)
            {
                return Result.Failure(
                    Error.Validation(ErrorCodes.OtpInvalidOrExpired, _l["otp.invalidOrExpired"])
                );
            }
        }
        else
        {
            // Manual-entry OTP path — unchanged behaviour.
            var otpResult = await _otpService.VerifyOtpAsync(
                request.Email,
                request.Code,
                OtpPurpose.PasswordReset,
                ct
            );

            if (!otpResult.IsValid)
            {
                return Result.Failure(
                    Error.Validation(ErrorCodes.OtpInvalidOrExpired, _l["otp.invalidOrExpired"])
                );
            }
        }

        if (allAdmins.Count == 0)
        {
            return Result.Failure(Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin")));
        }

        // Resolve which workspaces to reset:
        //   - Token match found  → the magic-link token is bound to exactly one admin record
        //     (AdminRequestPasswordResetCommandHandler resolves a single admin for that method);
        //     never widen to sibling workspaces sharing the same email.
        //   - TenantIds null/empty → reset ALL workspaces (the "select all" case)
        //   - TenantIds populated  → reset only the selected workspaces (multi-select)
        IReadOnlyList<Domain.Entities.Admin> adminsToReset;
        if (tokenAdmin is not null)
        {
            adminsToReset = [tokenAdmin];
        }
        else if (request.TenantIds != null && request.TenantIds.Length > 0)
        {
            // Decrypt the encrypted tenantIds provided by the frontend. A malformed/
            // stale entry is excluded rather than crashing the whole reset request --
            // it can only narrow which of the caller's own workspaces get reset, never
            // widen it (see reports/system-recovery/SCRIPE_Encrypted_Id_Safe_Decode_Contract.md
            // case D: this list only ever selects among the OTP-authenticated caller's
            // own accounts, so silently dropping one bad entry is fail-safe, not
            // fail-open).
            var decryptedTenantIds = request
                .TenantIds.Select(tid => _idEncryption.TryDecrypt(tid))
                .Where(id => id.HasValue)
                .Select(id => id!.Value)
                .ToList();

            var selectedTenantIds = decryptedTenantIds.Where(id => id != Guid.Empty).ToHashSet();

            // Also allow Guid.Empty to represent platform admin (TenantId == null)
            var includePlatformAdmin = decryptedTenantIds.Any(id => id == Guid.Empty);

            adminsToReset = allAdmins
                .Where(a =>
                    (a.TenantId.HasValue && selectedTenantIds.Contains(a.TenantId.Value))
                    || (!a.TenantId.HasValue && includePlatformAdmin)
                )
                .ToList();

            if (adminsToReset.Count == 0)
            {
                return Result.Failure(Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin")));
            }
        }
        else
        {
            // No selection provided — reset all workspaces
            adminsToReset = allAdmins;
        }

        if (_passwordValidator is not null)
        {
            foreach (var tenantId in adminsToReset.Select(a => a.TenantId).Distinct())
            {
                var policyResult = await _passwordValidator.ValidateAsync(
                    request.NewPassword,
                    tenantId,
                    ct
                );
                if (policyResult.IsFailure)
                {
                    return policyResult.Error;
                }
            }
        }

        // Apply the same new password hash to every selected admin record
        var hashedPassword = _passwordHasher.Hash(request.NewPassword);
        var nowUtc = DateTime.UtcNow;
        foreach (var admin in adminsToReset)
        {
            admin.PasswordHash = hashedPassword;
            admin.PasswordLastChanged = nowUtc;
            admin.MustChangePassword = false;
            admin.FailedLoginAttempts = 0;
            admin.LockoutEnd = null;
            admin.PasswordResetTokenHash = null;
            admin.PasswordResetTokenExpiry = null;
        }

        // Invalidate all password reset OTPs for this email (once, after all resets). Harmless
        // no-op on the token path — also covers the case where both delivery methods were
        // requested, so using one invalidates the other.
        await _otpService.InvalidateAllOtpsAsync(request.Email, OtpPurpose.PasswordReset, ct);

        // OWASP ASVS V3.3.3: Invalidate ALL active sessions after password reset.
        // Password reset is the strongest signal of suspected compromise — the admin
        // is resetting because they can't log in or suspect their account was stolen.
        // ALL existing refresh tokens MUST be revoked to terminate attacker sessions.
        foreach (var admin in adminsToReset)
        {
            await _refreshTokenRepository.RevokeAllForAdminAsync(
                admin.Id,
                "Password reset via OTP \u2014 all sessions revoked (OWASP V3.3.3)",
                ct
            );
        }
        _logger.LogInformation(
            "All sessions revoked for {Count} admin(s) after OTP password reset for {Email}",
            adminsToReset.Count,
            request.Email
        );

        await _unitOfWork.SaveChangesAsync(ct);

        foreach (var admin in adminsToReset)
        {
            _auditHubSubscriptions.RequestAdminRevocation(admin.Id);
        }

        // Revoking the refresh tokens alone doesn't touch any access token these admins'
        // devices already hold \u2014 it would otherwise stay valid for its full remaining
        // lifetime. Mark each account so the next request with that token is rejected
        // outright, mirroring the User-side fix in ResetPasswordWithOtpCommandHandler.
        foreach (var admin in adminsToReset)
        {
            await _revocationCache.MarkRevokedAsync(admin.Id, ct);
        }

        // Notify the account owner a password change happened \u2014 one email regardless of how
        // many workspaces were reset, since they all share this email address. A failed
        // notification must never fail the reset itself (mirrors the send patterns above).
        try
        {
            await _emailSender
                .ForRole(EmailSenderRole.Auth)
                .SendTemplatedEmailAsync(
                    request.Email,
                    "PasswordChanged",
                    new Dictionary<string, string>
                    {
                        { "UserName", adminsToReset[0].FirstName ?? adminsToReset[0].Username },
                    },
                    ct
                );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send admin password-changed notification email");
        }

        return Result.Success();
    }
}
