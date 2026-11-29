using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Application.Idempotency;
using Core.Domain.Enums;

namespace Core.Application.Features.Notification.Commands;

/// <summary>
/// Send a notification to user(s).
/// </summary>
public sealed record SendNotificationCommand(
    string Title,
    string Body,
    NotificationTarget Target,
    Guid? UserId,
    Guid? TenantId,
    NotificationType Type = NotificationType.Info,
    NotificationCategory Category = NotificationCategory.General,
    string? ActionUrl = null,
    string? MetadataJson = null
) : ICommand, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Communication.Notifications.Enabled";
}

/// <summary>
/// Mark a single notification as read.
/// </summary>
public sealed record MarkAsReadCommand(string NotificationId, Guid UserId)
    : ICommand,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Mark all notifications as read for a user.
/// </summary>
public sealed record MarkAllAsReadCommand(Guid UserId) : ICommand, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Delete a notification for a user.
/// </summary>
public sealed record DeleteNotificationCommand(string NotificationId, Guid UserId)
    : ICommand,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Update notification preferences for a user.
/// </summary>
public sealed record UpdatePreferencesCommand(Guid UserId, List<PreferenceItem> Preferences)
    : ICommand,
        IIdempotentCommand
{
    public byte[]? RowVersion { get; set; }
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
