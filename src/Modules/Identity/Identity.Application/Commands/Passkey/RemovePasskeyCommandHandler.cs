using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Remove a passkey by ID.
/// </summary>
public sealed class RemovePasskeyHandler : IRequestHandler<RemovePasskeyCommand, Result>
{
    private readonly ICurrentUser _currentUser;
    private readonly IAdminPasskeyRepository _passkeyRepository;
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
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        ILocalizer localizer,
        ILogger<RemovePasskeyHandler> logger,
        INotificationService? notificationService = null
    )
    {
        _currentUser = currentUser;
        _passkeyRepository = passkeyRepository;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _l = localizer;
        _logger = logger;
        _notificationService = notificationService;
    }

    /// <summary>
    /// Handles the remove passkey operation.
    /// </summary>
    public async Task<Result> Handle(RemovePasskeyCommand request, CancellationToken ct)
    {
        var adminId = _currentUser.Id;
        if (!adminId.HasValue)
            return Error.Unauthorized(ErrorCodes.Unauthorized, "Authentication required");

        var passkey = await _passkeyRepository.GetByIdAsync(request.PasskeyId, ct);
        if (passkey is null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("passkey"));

        if (passkey.AdminId != adminId.Value)
            return Error.Forbidden(ErrorCodes.Forbidden, "You can only remove your own passkeys.");

        _passkeyRepository.Delete(passkey);
        await _unitOfWork.SaveChangesAsync(ct);

        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.PasskeyRemoved,
            System.Text.Json.JsonSerializer.Serialize(
                new
                {
                    AdminId = adminId.Value,
                    PasskeyId = request.PasskeyId,
                    DeviceName = passkey.DeviceName,
                }
            ),
            ct
        );

        if (_notificationService is not null)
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

        _logger.LogInformation(
            "Passkey {PasskeyId} removed for admin {AdminId}, device: {DeviceName}",
            request.PasskeyId,
            adminId.Value,
            passkey.DeviceName
        );

        return Result.Success();
    }
}
