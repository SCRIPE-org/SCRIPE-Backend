using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using Identity.Domain.ValueObjects;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for <see cref="RegenerateBackupCodesCommand"/>.
/// </summary>
public sealed class RegenerateBackupCodesCommandHandler
    : IRequestHandler<RegenerateBackupCodesCommand, Result<IReadOnlyList<string>>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ITfaService _tfaService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly ILocalizer _l;
    private readonly ICurrentUser? _currentUser;

    /// <summary>
    /// Initializes a new instance of the <see cref="RegenerateBackupCodesCommandHandler"/> class.
    /// </summary>
    public RegenerateBackupCodesCommandHandler(
        IAdminRepository adminRepository,
        ITfaService tfaService,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        ILocalizer localizer,
        ICurrentUser? currentUser = null
    )
    {
        _adminRepository = adminRepository;
        _tfaService = tfaService;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _l = localizer;
        _currentUser = currentUser;
    }

    /// <summary>
    /// Verifies the caller's TOTP code and generates fresh single-use backup codes.
    /// </summary>
    public async Task<Result<IReadOnlyList<string>>> Handle(
        RegenerateBackupCodesCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser?.IsImpersonating == true)
        {
            return Error.Forbidden(
                ErrorCodes.ImpersonationWriteForbidden,
                _l["auth.impersonationWriteForbidden"]
            );
        }
        var admin = await _adminRepository.GetByIdAsync(request.AdminId, ct);
        if (admin == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        if (!admin.IsTwoFactorEnabled || string.IsNullOrEmpty(admin.TwoFactorSecret))
        {
            return Error.Validation(ErrorCodes.TwoFactorNotEnabled, _l["twoFactor.notEnabled"]);
        }

        // Verify identity with current 2FA code and prevent same-window TOTP replay
        if (
            !_tfaService.VerifyCode(admin.TwoFactorSecret, request.TwoFactorCode)
            || !admin.CheckAndTrackTotpReplay(request.TwoFactorCode, _tfaService.HashCode)
        )
        {
            return Error.Validation(ErrorCodes.TwoFactorInvalidCode, _l["twoFactor.invalidCode"]);
        }

        // Generate new backup codes using the exact same BackupCodes/SHA-256 format Verify2FA checks
        var backupCodes = _tfaService.GenerateBackupCodes(10);
        var hashedCodes = backupCodes.Select(_tfaService.HashBackupCode).ToList();

        admin.BackupCodesJson = BackupCodes.Create(hashedCodes).Serialize();
        admin.AdvanceRowVersion();
        _adminRepository.Update(admin);
        await _unitOfWork.SaveChangesAsync(ct);

        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.BackupCodesRegenerated,
            System.Text.Json.JsonSerializer.Serialize(
                new { AdminId = request.AdminId, CodesGenerated = backupCodes.Count }
            ),
            ct
        );

        return Result.Success<IReadOnlyList<string>>(backupCodes);
    }
}
