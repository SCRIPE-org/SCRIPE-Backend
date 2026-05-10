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
/// Handler for enabling 2FA.
/// Generates secret, QR code, and backup codes.
/// </summary>
public sealed class Enable2FACommandHandler : ICommandHandler<Enable2FACommand, Enable2FAResult>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ITfaService _tfaService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly ILocalizer _l;

    public Enable2FACommandHandler(
        IAdminRepository adminRepository,
        ITfaService tfaService,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        ILocalizer localizer
    )
    {
        _adminRepository = adminRepository;
        _tfaService = tfaService;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _l = localizer;
    }

    public async Task<Result<Enable2FAResult>> Handle(
        Enable2FACommand request,
        CancellationToken ct
    )
    {
        var admin = await _adminRepository.GetByIdAsync(request.AdminId, ct);
        if (admin == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        if (admin.IsTwoFactorEnabled)
        {
            return Error.Conflict(
                ErrorCodes.TwoFactorAlreadyEnabled,
                _l["twoFactor.alreadyEnabled"]
            );
        }

        // Generate 2FA setup info
        var email = admin.Username; // Use username as identifier
        var setupInfo = _tfaService.GenerateSetupInfo(email);

        // Generate backup codes
        var backupCodes = _tfaService.GenerateBackupCodes(10);
        var hashedBackupCodes = backupCodes.Select(_tfaService.HashBackupCode).ToList();

        // Store secret and hashed backup codes (NOT enabled yet - user must verify first)
        admin.TwoFactorSecret = setupInfo.Secret;
        admin.BackupCodesJson = JsonSerializer.Serialize(hashedBackupCodes);
        // Note: IsTwoFactorEnabled remains false until user confirms with Confirm2FACommand

        _adminRepository.Update(admin);
        await _unitOfWork.SaveChangesAsync(ct);

        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.TwoFactorEnabled,
            JsonSerializer.Serialize(
                new
                {
                    AdminId = admin.Id,
                    Username = admin.Username,
                    Stage = "Setup",
                }
            ),
            ct
        );

        return new Enable2FAResult(
            QrCodeDataUri: setupInfo.QrCodeDataUri,
            ManualEntryKey: setupInfo.ManualEntryKey,
            BackupCodes: backupCodes // Return plain codes for user to save
        );
    }
}
