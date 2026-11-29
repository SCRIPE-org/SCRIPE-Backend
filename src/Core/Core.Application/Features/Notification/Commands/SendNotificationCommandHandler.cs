using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Core.Application.Features.Notification.Commands;

/// <summary>
/// Handle sending a notification: persist + push via SignalR.
/// </summary>
public sealed class SendNotificationCommandHandler
    : IRequestHandler<SendNotificationCommand, Result>
{
    private readonly INotificationService _notificationService;
    private readonly ILocalizer _l;
    private readonly ILogger<SendNotificationCommandHandler> _logger;
    private readonly ICurrentUser _currentUser;

    public SendNotificationCommandHandler(
        INotificationService notificationService,
        ILocalizer localizer,
        ILogger<SendNotificationCommandHandler> logger,
        ICurrentUser currentUser
    )
    {
        _notificationService = notificationService;
        _l = localizer;
        _logger = logger;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(
        SendNotificationCommand request,
        CancellationToken cancellationToken
    )
    {
        // Tenant context is authoritative for tenant-scoped callers. A tenantless caller must
        // prove access to any explicitly selected tenant through the existing PBAC policy; only
        // the protected system admin may send a platform-wide notification with no tenant scope.
        var tenantId = _currentUser.EffectiveTenantId ?? request.TenantId;
        if (!_currentUser.IsSystemProtectedAdmin)
        {
            if (
                tenantId is null
                || !_currentUser.HasPermissionForTenant("notifications.create", tenantId)
            )
            {
                return Result.Failure(
                    Error.Forbidden("You are not authorized to send notifications for this tenant.")
                );
            }
        }

        await _notificationService.SendAsync(
            request.Title,
            request.Body,
            request.Type,
            request.Target,
            request.UserId,
            tenantId,
            request.Category,
            request.ActionUrl,
            request.MetadataJson,
            cancellationToken
        );

        _logger.LogInformation(
            "Notification sent: {Title} → {Target} {UserId}",
            request.Title,
            request.Target,
            request.UserId
        );

        return Result.Success();
    }
}
