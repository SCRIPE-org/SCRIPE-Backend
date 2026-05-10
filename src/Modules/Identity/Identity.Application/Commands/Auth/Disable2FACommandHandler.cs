using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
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
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly ILocalizer _l;

    public Disable2FACommandHandler(
        IAdminRepository adminRepository,
        IPasswordHasher passwordHasher,
        ITfaService tfaService,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        ILocalizer localizer
    )
    {
        _adminRepository = adminRepository;
        _passwordHasher = passwordHasher;
        _tfaService = tfaService;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _l = localizer;
    }

    public async Task<Result<bool>> Handle(Disable2FACommand request, CancellationToken ct)
    {
        var admin = await _adminRepository.GetByIdAsync(request.AdminId, ct);
        if (admin == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        // Verify password for security
        if (!_passwordHasher.Verify(request.Password, admin.PasswordHash))
        {
            return Error.Unauthorized(ErrorCodes.PasswordIncorrect, _l["password.incorrect"]);
        }

        if (!admin.IsTwoFactorEnabled)
        {
            return Error.Validation(ErrorCodes.TwoFactorNotEnabled, _l["twoFactor.notEnabled"]);
        }

        // ── Verify TOTP code or backup code ──────────────────
        if (string.IsNullOrWhiteSpace(request.TwoFactorCode))
        {
            return Error.Validation(ErrorCodes.TwoFactorCodeRequired, _l["twoFactor.codeRequired"]);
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
            return Error.Unauthorized(ErrorCodes.TwoFactorInvalidCode, _l["twoFactor.invalidCode"]);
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
