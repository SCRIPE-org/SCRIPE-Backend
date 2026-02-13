using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for disabling 2FA.
/// Requires password + valid TOTP code or backup code.
/// </summary>
public sealed class Disable2FACommandHandler : ICommandHandler<Disable2FACommand, bool>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ITfaService _tfaService;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;

    public Disable2FACommandHandler(
        IAdminRepository adminRepository,
        IPasswordHasher passwordHasher,
        ITfaService tfaService,
        IUnitOfWork unitOfWork,
        IAuditService auditService
    )
    {
        _adminRepository = adminRepository;
        _passwordHasher = passwordHasher;
        _tfaService = tfaService;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
    }

    public async Task<Result<bool>> Handle(Disable2FACommand request, CancellationToken ct)
    {
        var admin = await _adminRepository.GetByIdAsync(request.AdminId, ct);
        if (admin == null)
        {
            return Error.NotFound("Admin not found");
        }

        // Verify password for security
        if (!_passwordHasher.Verify(request.Password, admin.PasswordHash))
        {
            return Error.Unauthorized("Invalid password");
        }

        if (!admin.IsTwoFactorEnabled)
        {
            return Error.Validation("2FA is not enabled");
        }

        // ── Verify TOTP code or backup code ──────────────────
        if (string.IsNullOrWhiteSpace(request.TwoFactorCode))
        {
            return Error.Validation("2FA verification code is required");
        }

        bool codeVerified = false;
        bool usedBackupCode = false;

        // Try TOTP first
        if (!string.IsNullOrEmpty(admin.TwoFactorSecret))
        {
            codeVerified = _tfaService.VerifyCode(admin.TwoFactorSecret, request.TwoFactorCode);
        }

        // If TOTP didn't match, try backup codes
        if (!codeVerified && !string.IsNullOrEmpty(admin.BackupCodesJson))
        {
            var hashedCodes = JsonSerializer.Deserialize<List<string>>(admin.BackupCodesJson) ?? [];
            if (_tfaService.VerifyBackupCode(request.TwoFactorCode, hashedCodes))
            {
                codeVerified = true;
                usedBackupCode = true;

                // Consume the backup code (remove from list)
                var hashedInput = _tfaService.HashBackupCode(request.TwoFactorCode);
                hashedCodes.RemoveAll(c => c == hashedInput);
                admin.BackupCodesJson = JsonSerializer.Serialize(hashedCodes);
            }
        }

        if (!codeVerified)
        {
            return Error.Unauthorized("Invalid 2FA code");
        }

        // Clear 2FA data
        admin.IsTwoFactorEnabled = false;
        admin.TwoFactorSecret = null;
        admin.BackupCodesJson = null;
        admin.LastTwoFactorCodeUsed = null;
        admin.LastTwoFactorCodeUsedAt = null;

        _adminRepository.Update(admin);
        await _unitOfWork.SaveChangesAsync(ct);

        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.TwoFactorDisabled,
            JsonSerializer.Serialize(
                new
                {
                    AdminId = admin.Id,
                    Username = admin.Username,
                    UsedBackupCode = usedBackupCode,
                }
            ),
            ct
        );

        return true;
    }
}
