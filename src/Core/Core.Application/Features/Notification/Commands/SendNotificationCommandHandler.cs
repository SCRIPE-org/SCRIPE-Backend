using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Core.Application.Features.Notification.Commands;


/// <summary>
/// Handle sending a notification: persist + push via SignalR.
/// </summary>
public sealed class SendNotificationCommandHandler : IRequestHandler<SendNotificationCommand, Result>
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

    public async Task<Result> Handle(SendNotificationCommand request, CancellationToken cancellationToken)
    {
        // Never trust a client-supplied TenantId for a tenant-scoped caller — force it to their
        // own tenant so an ordinary admin cannot target another tenant's users (Target.Tenant) or
        // stamp another tenant's id onto a User/Role-targeted notification. Only a platform-level
        // caller (no TenantId of their own) may explicitly target/stamp an arbitrary tenant —
        // needed for the legitimate "platform admin broadcasts to tenant X" use case.
        var tenantId = _currentUser.TenantId ?? request.TenantId;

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
