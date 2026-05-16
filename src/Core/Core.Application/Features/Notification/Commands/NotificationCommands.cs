using Core.Application.Abstractions;
using Core.Application.DTOs;
using AstraFlow.Mediator;
using Core.Domain.Enums;
using Core.Application.Common;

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
) : IRequest<Result>, IRequireFeature
{
    public string RequiredFeatureName => "Communication.Notifications.Enabled";
}

/// <summary>
/// Mark a single notification as read.
/// </summary>
public sealed record MarkAsReadCommand(string NotificationId, Guid UserId) : IRequest<Result>;

/// <summary>
/// Mark all notifications as read for a user.
/// </summary>
public sealed record MarkAllAsReadCommand(Guid UserId) : IRequest<Result>;

/// <summary>
/// Delete a notification.
/// </summary>
public sealed record DeleteNotificationCommand(string NotificationId) : IRequest<Result>;

/// <summary>
/// Update notification preferences for a user.
/// </summary>
public sealed record UpdatePreferencesCommand(Guid UserId, List<PreferenceItem> Preferences)
    : IRequest<Result>;
