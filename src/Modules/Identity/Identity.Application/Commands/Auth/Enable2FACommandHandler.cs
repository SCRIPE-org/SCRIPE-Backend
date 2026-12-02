using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for enabling 2FA.
/// Generates secret, QR code, and backup codes.
/// </summary>
public sealed class Enable2FACommandHandler
    : IRequestHandler<Enable2FACommand, Result<Enable2FAResult>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ITfaService _tfaService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly ILocalizer _l;
    private readonly IFeatureChecker? _featureChecker;
    private readonly ICurrentUser? _currentUser;

    /// <summary>
    /// Initializes a new instance of the <see cref="Enable2FACommandHandler"/> class.
    /// </summary>
    public Enable2FACommandHandler(
        IAdminRepository adminRepository,
        ITfaService tfaService,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        ILocalizer localizer,
        IFeatureChecker? featureChecker = null,
        ICurrentUser? currentUser = null
    )
    {
        _adminRepository = adminRepository;
        _tfaService = tfaService;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _l = localizer;
        _featureChecker = featureChecker;
        _currentUser = currentUser;
    }

    /// <summary>
    /// Handles the enable2 f a operation.
    /// </summary>
    public async Task<Result<Enable2FAResult>> Handle(
        Enable2FACommand request,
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

        if (
            _currentUser?.Id is { } callerId
            && callerId != Guid.Empty
            && callerId != request.AdminId
        )
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"]);
        }

        var admin =
            await _adminRepository.GetByIdTrackedIgnoreFiltersAsync(request.AdminId, ct)
            ?? await _adminRepository.GetByIdAsync(request.AdminId, ct);
        if (admin == null || admin.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        if (!admin.IsActive)
        {
            return Error.Forbidden(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"]);
        }

        if (
            admin.TenantId is Guid tid
            && tid != Guid.Empty
            && _featureChecker is not null
            && !await _featureChecker.IsEnabledAsync(tid, "Identity.2FA.Enabled", ct)
        )
        {
            return Error.Forbidden("Entitlements.FeatureDisabled", _l["feature.notAvailable"]);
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

        // Protect TOTP secret at rest while returning plaintext setup key/QR once for enrollment.
        var persistedSecret = _tfaService.ProtectSecret(setupInfo.Secret);
        if (string.IsNullOrEmpty(persistedSecret))
            persistedSecret = setupInfo.Secret;

        // Store secret and hashed backup codes (NOT enabled yet - user must verify first)
        admin.EnableTwoFactor(persistedSecret, hashedBackupCodes);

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
