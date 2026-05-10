using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Core.Application.Features.Notification.Commands;


/// <summary>
/// Mark all notifications as read for a user.
/// </summary>
public sealed class MarkAllAsReadCommandHandler : ICommandHandler<MarkAllAsReadCommand>
{
    private readonly INotificationRepository _repo;
    private readonly ILogger<MarkAllAsReadCommandHandler> _logger;

    public MarkAllAsReadCommandHandler(
        INotificationRepository repo,
        ILogger<MarkAllAsReadCommandHandler> logger
    )
    {
        _repo = repo;
        _logger = logger;
    }

    public async Task<Result> Handle(MarkAllAsReadCommand request, CancellationToken ct)
    {
        var count = await _repo.MarkAllAsReadAsync(request.UserId, ct);
        _logger.LogInformation(
            "Marked {Count} notifications as read for user {UserId}",
            count,
            request.UserId
        );
        return Result.Success();
    }
}
