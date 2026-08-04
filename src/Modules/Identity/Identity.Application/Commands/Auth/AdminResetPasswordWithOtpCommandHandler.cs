using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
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
    private readonly ILogger<AdminResetPasswordWithOtpCommandHandler> _logger;
    private readonly ILocalizer _l;

    public AdminResetPasswordWithOtpCommandHandler(
        IOtpService otpService,
        IAdminRepository adminRepository,
        IPasswordHasher passwordHasher,
        IIdentityUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        IRefreshTokenRepository refreshTokenRepository,
        IAccountRevocationCache revocationCache,
        ILogger<AdminResetPasswordWithOtpCommandHandler> logger,
        ILocalizer localizer
    )
    {
        _otpService = otpService;
        _adminRepository = adminRepository;
        _passwordHasher = passwordHasher;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _refreshTokenRepository = refreshTokenRepository;
        _revocationCache = revocationCache;
        _logger = logger;
        _l = localizer;
    }

    public async Task<Result> Handle(AdminResetPasswordWithOtpCommand request, CancellationToken ct)
    {
        // Verify and consume OTP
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

        // Load ALL admin records for this email across all tenants (tracked — bypasses tenant filter).
        var allAdmins = await _adminRepository.GetAllByEmailForPasswordResetAsync(request.Email, ct);

        if (allAdmins.Count == 0)
        {
            return Result.Failure(Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin")));
        }

        // Resolve which workspaces to reset:
        //   - TenantIds null/empty → reset ALL workspaces (the "select all" case)
        //   - TenantIds populated  → reset only the selected workspaces (multi-select)
        IReadOnlyList<Domain.Entities.Admin> adminsToReset;
        if (request.TenantIds != null && request.TenantIds.Length > 0)
        {
            // Decrypt the encrypted tenantIds provided by the frontend. A malformed/
            // stale entry is excluded rather than crashing the whole reset request --
            // it can only narrow which of the caller's own workspaces get reset, never
            // widen it (see reports/system-recovery/SCRIPE_Encrypted_Id_Safe_Decode_Contract.md
            // case D: this list only ever selects among the OTP-authenticated caller's
            // own accounts, so silently dropping one bad entry is fail-safe, not
            // fail-open).
            var decryptedTenantIds = request.TenantIds
                .Select(tid => _idEncryption.TryDecrypt(tid))
                .Where(id => id.HasValue)
                .Select(id => id!.Value)
                .ToList();

            var selectedTenantIds = decryptedTenantIds
                .Where(id => id != Guid.Empty)
                .ToHashSet();

            // Also allow Guid.Empty to represent platform admin (TenantId == null)
            var includePlatformAdmin = decryptedTenantIds
                .Any(id => id == Guid.Empty);

            adminsToReset = allAdmins
                .Where(a =>
                    (a.TenantId.HasValue && selectedTenantIds.Contains(a.TenantId.Value)) ||
                    (!a.TenantId.HasValue && includePlatformAdmin))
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

        // Apply the same new password hash to every selected admin record
        var hashedPassword = _passwordHasher.Hash(request.NewPassword);
        foreach (var admin in adminsToReset)
        {
            admin.PasswordHash = hashedPassword;
            admin.FailedLoginAttempts = 0;
            admin.LockoutEnd = null;
        }

        // Invalidate all password reset OTPs for this email (once, after all resets)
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

        // Revoking the refresh tokens alone doesn't touch any access token these admins'
        // devices already hold \u2014 it would otherwise stay valid for its full remaining
        // lifetime. Mark each account so the next request with that token is rejected
        // outright, mirroring the User-side fix in ResetPasswordWithOtpCommandHandler.
        foreach (var admin in adminsToReset)
        {
            _revocationCache.MarkRevoked(admin.Id);
        }

        return Result.Success();
    }
}
