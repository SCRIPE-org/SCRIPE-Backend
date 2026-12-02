using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Identity.Application.Abstractions;
using Identity.Application.Services;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Remove a registered passkey by encrypted ID, enforcing owner match and last-credential protection.
/// </summary>
public sealed class RemovePasskeyHandler : IRequestHandler<RemovePasskeyCommand, Result>
{
    private readonly ICurrentUser _currentUser;
    private readonly IAdminPasskeyRepository _passkeyRepository;
    private readonly ISudoService _sudoService;
    private readonly IIdEncryptionService _idEncryptionService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly ILocalizer _l;
    private readonly ILogger<RemovePasskeyHandler> _logger;
    private readonly INotificationService? _notificationService;

    /// <summary>
    /// Initializes a new instance of the <see cref="RemovePasskeyHandler"/> class.
    /// </summary>
    public RemovePasskeyHandler(
        ICurrentUser currentUser,
        IAdminPasskeyRepository passkeyRepository,
        ISudoService sudoService,
        IIdEncryptionService idEncryptionService,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        ILocalizer localizer,
        ILogger<RemovePasskeyHandler> logger,
        INotificationService? notificationService = null
    )
    {
        _currentUser = currentUser;
        _passkeyRepository = passkeyRepository;
        _sudoService = sudoService;
        _idEncryptionService = idEncryptionService;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _l = localizer;
        _logger = logger;
        _notificationService = notificationService;
    }

    /// <summary>
    /// Handles removing the target passkey for the authenticated administrator.
    /// </summary>
    public async Task<Result> Handle(RemovePasskeyCommand request, CancellationToken ct)
    {
        var adminId = _currentUser.Id;
        if (!adminId.HasValue)
        {
            return Error.Unauthorized(
                ErrorCodes.Unauthorized,
                IdentityLocalizationFallback.Get(
                    _l,
                    "auth.notAuthenticated",
                    "Authentication required"
                )
            );
        }

        if (_currentUser.IsImpersonating)
        {
            return Error.Forbidden(
                ErrorCodes.ImpersonationWriteForbidden,
                IdentityLocalizationFallback.Get(
                    _l,
                    "auth.impersonationWriteForbidden",
                    "Personal preferences and pinned workspaces cannot be modified while impersonating another administrator."
                )
            );
        }

        var passkeyId = _idEncryptionService.TryDecrypt(request.PasskeyId);
        if (!passkeyId.HasValue)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("passkey"));

        var passkey = await _passkeyRepository.GetByIdAsync(passkeyId.Value, ct);
        if (passkey is null || passkey.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("passkey"));

        if (passkey.AdminId != adminId.Value)
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                IdentityLocalizationFallback.Get(
                    _l,
                    "passkey.removeOwnOnly",
                    "You can only remove your own passkeys."
                )
            );
        }

        var guardResult = await _sudoService.CanRemovePasskeyAsync(adminId.Value, passkey.Id, ct);
        if (guardResult.IsFailure)
            return guardResult.Error;

        _passkeyRepository.Delete(passkey);
        await _unitOfWork.SaveChangesAsync(ct);

        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.PasskeyRemoved,
            JsonSerializer.Serialize(
                new
                {
                    AdminId = adminId.Value,
                    PasskeyId = passkey.Id,
                    DeviceName = passkey.DeviceName,
                }
            ),
            ct
        );

        if (_notificationService is not null)
        {
            try
            {
                await _notificationService.SendAsync(
                    "WebAuthn Passkey Revoked",
                    $"Hardware passkey '{passkey.DeviceName}' was removed from your account.",
                    NotificationType.Warning,
                    NotificationTarget.User,
                    userId: adminId.Value,
                    tenantId: _currentUser.TenantId,
                    category: NotificationCategory.Security,
                    actionUrl: "/account/security",
                    ct: ct
                );
            }
            catch (Exception notifEx)
            {
                _logger.LogWarning(
                    notifEx,
                    "Non-fatal failure dispatching passkey revocation notification for admin {AdminId}",
                    adminId.Value
                );
            }
        }

        _logger.LogInformation(
            "Passkey {PasskeyId} removed for admin {AdminId}, device: {DeviceName}",
            passkey.Id,
            adminId.Value,
            passkey.DeviceName
        );

        return Result.Success();
    }
}
