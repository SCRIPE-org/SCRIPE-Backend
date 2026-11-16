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
/// Handler to confirm 2FA setup.
/// Verifies the code and enables 2FA if valid.
/// </summary>
public sealed class Confirm2FACommandHandler : IRequestHandler<Confirm2FACommand, Result<bool>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ITfaService _tfaService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly ILocalizer _l;
    private readonly INotificationService? _notificationService;
    private readonly IFeatureChecker? _featureChecker;

    /// <summary>
    /// Initializes a new instance of the <see cref="Confirm2FACommandHandler"/> class.
    /// </summary>
    public Confirm2FACommandHandler(
        IAdminRepository adminRepository,
        ITfaService tfaService,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        ILocalizer localizer,
        INotificationService? notificationService = null,
        IFeatureChecker? featureChecker = null
    )
    {
        _adminRepository = adminRepository;
        _tfaService = tfaService;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _l = localizer;
        _notificationService = notificationService;
        _featureChecker = featureChecker;
    }

    /// <summary>
    /// Handles the confirm2 f a operation.
    /// </summary>
    public async Task<Result<bool>> Handle(Confirm2FACommand request, CancellationToken ct)
    {
        var admin = await _adminRepository.GetByIdAsync(request.AdminId, ct);
        if (admin == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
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

        if (string.IsNullOrEmpty(admin.TwoFactorSecret))
        {
            return Error.Validation(ErrorCodes.TwoFactorNotInitiated, _l["twoFactor.notInitiated"]);
        }

        // Verify the code
        if (!_tfaService.VerifyCode(admin.TwoFactorSecret, request.Code))
        {
            return Error.Validation(ErrorCodes.TwoFactorInvalidCode, _l["twoFactor.invalidCode"]);
        }

        // Enable 2FA
        admin.ConfirmTwoFactor();

        _adminRepository.Update(admin);
        await _unitOfWork.SaveChangesAsync(ct);

        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.TwoFactorEnabled,
            JsonSerializer.Serialize(
                new
                {
                    AdminId = admin.Id,
                    Username = admin.Username,
                    Stage = "Confirmed",
                }
            ),
            ct
        );

        if (_notificationService is not null)
        {
            await _notificationService.SendAsync(
                "Two-Factor Authentication (2FA) Enabled",
                "TOTP Multi-Factor Authentication is now active on your enterprise account.",
                Core.Domain.Enums.NotificationType.Info,
                Core.Domain.Enums.NotificationTarget.User,
                userId: admin.Id,
                tenantId: admin.TenantId,
                category: Core.Domain.Enums.NotificationCategory.Security,
                actionUrl: "/account/security",
                ct: ct
            );
        }

        return true;
    }
}
