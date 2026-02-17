using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Core.Application.Features.Notification.Commands;

/// <summary>
/// Handle sending a notification: persist + push via SignalR.
/// </summary>
public sealed class SendNotificationCommandHandler : ICommandHandler<SendNotificationCommand>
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

    public async Task<Result> Handle(SendNotificationCommand request, CancellationToken ct)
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
            ct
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

/// <summary>
/// Mark a single notification as read.
/// </summary>
public sealed class MarkAsReadCommandHandler : ICommandHandler<MarkAsReadCommand>
{
    private readonly INotificationRepository _repo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    public MarkAsReadCommandHandler(
        INotificationRepository repo,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _repo = repo;
        _idEncryption = idEncryption;
        _l = localizer;
    }

    public async Task<Result> Handle(MarkAsReadCommand request, CancellationToken ct)
    {
        var decryptedId = _idEncryption.TryDecrypt(request.NotificationId);
        if (decryptedId is null)
            return Result.Failure(new Error("Notification.InvalidId", "Invalid notification ID."));

        var success = await _repo.MarkAsReadAsync(decryptedId.Value, request.UserId, ct);
        return success
            ? Result.Success()
            : Result.Failure(new Error("Notification.NotFound", _l.NotFound("notification")));
    }
}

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

/// <summary>
/// Delete a notification.
/// </summary>
public sealed class DeleteNotificationCommandHandler : ICommandHandler<DeleteNotificationCommand>
{
    private readonly INotificationRepository _repo;
    private readonly IIdEncryptionService _idEncryption;

    public DeleteNotificationCommandHandler(
        INotificationRepository repo,
        IIdEncryptionService idEncryption
    )
    {
        _repo = repo;
        _idEncryption = idEncryption;
    }

    public async Task<Result> Handle(DeleteNotificationCommand request, CancellationToken ct)
    {
        var decryptedId = _idEncryption.TryDecrypt(request.NotificationId);
        if (decryptedId is null)
            return Result.Failure(new Error("Notification.InvalidId", "Invalid notification ID."));

        await _repo.DeleteAsync(decryptedId.Value, ct);
        return Result.Success();
    }
}

/// <summary>
/// Update user's notification preferences (upsert pattern).
/// </summary>
public sealed class UpdatePreferencesCommandHandler : ICommandHandler<UpdatePreferencesCommand>
{
    private readonly INotificationPreferenceRepository _prefRepo;

    public UpdatePreferencesCommandHandler(INotificationPreferenceRepository prefRepo) =>
        _prefRepo = prefRepo;

    public async Task<Result> Handle(UpdatePreferencesCommand request, CancellationToken ct)
    {
        var existing = await _prefRepo.GetByUserIdAsync(request.UserId, ct);

        foreach (var item in request.Preferences)
        {
            var pref = existing.FirstOrDefault(p =>
                p.Channel == item.Channel && p.Category == item.Category
            );

            if (pref is not null)
            {
                // Update existing
                var tracked = await _prefRepo.GetByIdAsync(pref.Id, ct);
                if (tracked is not null)
                {
                    tracked.Enabled = item.Enabled;
                    tracked.QuietHoursStart = item.QuietHoursStart;
                    tracked.QuietHoursEnd = item.QuietHoursEnd;
                }
            }
            else
            {
                // Create new preference
                var newPref = new NotificationPreference
                {
                    Id = Guid.NewGuid(),
                    UserId = request.UserId,
                    Channel = item.Channel,
                    Category = item.Category,
                    Enabled = item.Enabled,
                    QuietHoursStart = item.QuietHoursStart,
                    QuietHoursEnd = item.QuietHoursEnd,
                };
                await _prefRepo.AddAsync(newPref, ct);
            }
        }

        await _prefRepo.SaveChangesAsync(ct);
        return Result.Success();
    }
}
