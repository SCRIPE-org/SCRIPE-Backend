using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for disabling 2FA.
/// Requires password + valid TOTP code or backup code.
/// </summary>
public sealed class Disable2FACommandHandler : IRequestHandler<Disable2FACommand, Result<bool>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ITfaService _tfaService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly ILocalizer _l;
    private readonly INotificationService? _notificationService;
    private readonly ILogger<Disable2FACommandHandler>? _logger;
    private readonly ICurrentUser? _currentUser;

    /// <summary>
    /// Initializes a new instance of the <see cref="Disable2FACommandHandler"/> class.
    /// </summary>
    public Disable2FACommandHandler(
        IAdminRepository adminRepository,
        IPasswordHasher passwordHasher,
        ITfaService tfaService,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        ILocalizer localizer,
        INotificationService? notificationService = null,
        ILogger<Disable2FACommandHandler>? logger = null,
        ICurrentUser? currentUser = null
    )
    {
        _adminRepository = adminRepository;
        _passwordHasher = passwordHasher;
        _tfaService = tfaService;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _l = localizer;
        _notificationService = notificationService;
        _logger = logger;
        _currentUser = currentUser;
    }

    /// <summary>
    /// Handles the disable2 f a operation.
    /// </summary>
    public async Task<Result<bool>> Handle(Disable2FACommand request, CancellationToken ct)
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
            codeVerified = admin.VerifyTotpCode(request.TwoFactorCode, _tfaService.VerifyCode);
        }

        // If TOTP didn't match, try backup codes
        if (!codeVerified)
        {
            if (admin.VerifyAndConsumeBackupCode(request.TwoFactorCode, _tfaService.HashBackupCode))
            {
                codeVerified = true;
                usedBackupCode = true;
            }
        }

        if (!codeVerified)
        {
            return Error.Unauthorized(ErrorCodes.TwoFactorInvalidCode, _l["twoFactor.invalidCode"]);
        }

        // Clear 2FA data
        admin.DisableTwoFactor();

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

        if (_notificationService is not null)
        {
            try
            {
                await _notificationService.SendAsync(
                    "Two-Factor Authentication (2FA) Disabled",
                    "TOTP Multi-Factor Authentication was disabled on your enterprise account.",
                    Core.Domain.Enums.NotificationType.Warning,
                    Core.Domain.Enums.NotificationTarget.User,
                    userId: admin.Id,
                    tenantId: admin.TenantId,
                    category: Core.Domain.Enums.NotificationCategory.Security,
                    actionUrl: "/account/security",
                    ct: ct
                );
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger?.LogWarning(
                    ex,
                    "Post-commit 2FA disablement notification failed for admin {AdminId}.",
                    admin.Id
                );
            }
        }

        return true;
    }
}
