using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;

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
    : ICommandHandler<AdminResetPasswordWithOtpCommand>
{
    private readonly IOtpService _otpService;
    private readonly IAdminRepository _adminRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    public AdminResetPasswordWithOtpCommandHandler(
        IOtpService otpService,
        IAdminRepository adminRepository,
        IPasswordHasher passwordHasher,
        IIdentityUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _otpService = otpService;
        _adminRepository = adminRepository;
        _passwordHasher = passwordHasher;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _l = localizer;
    }

    public async Task<Result> Handle(AdminResetPasswordWithOtpCommand request, CancellationToken ct)
    {
        // Verify OTP
        var result = await _otpService.VerifyOtpAsync(
            request.Email,
            request.Code,
            OtpPurpose.PasswordReset,
            ct
        );

        if (!result.IsValid)
        {
            return Result.Failure(
                Error.Validation(ErrorCodes.OtpInvalidOrExpired, _l["otp.invalidOrExpired"])
            );
        }

        // Resolve tenant scope — decrypt the encrypted tenantId if provided
        Guid? tenantId = null;
        if (!string.IsNullOrWhiteSpace(request.TenantId))
        {
            tenantId = _idEncryption.Decrypt(request.TenantId);
            if (tenantId == Guid.Empty) tenantId = null;
        }

        // Find admin by email — scoped to tenant if provided.
        // This is the critical fix: without tenantId, a platform super admin would have
        // their password reset when a tenant admin with the same email submits this request.
        var admin = await _adminRepository.GetByEmailAsync(request.Email, tenantId, ct);
        if (admin is null)
        {
            return Result.Failure(Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin")));
        }

        // Update password hash
        admin.PasswordHash = _passwordHasher.Hash(request.NewPassword);

        // Invalidate all password reset OTPs for this email
        await _otpService.InvalidateAllOtpsAsync(request.Email, OtpPurpose.PasswordReset, ct);

        // Reset lockout state
        admin.FailedLoginAttempts = 0;
        admin.LockoutEnd = null;

        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
