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

    public SendNotificationCommandHandler(
        INotificationService notificationService,
        ILocalizer localizer,
        ILogger<SendNotificationCommandHandler> logger
    )
    {
        _notificationService = notificationService;
        _l = localizer;
        _logger = logger;
    }

    public async Task<Result> Handle(SendNotificationCommand request, CancellationToken cancellationToken)
    {
        await _notificationService.SendAsync(
            request.Title,
            request.Body,
            request.Type,
            request.Target,
            request.UserId,
            request.TenantId,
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
