using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Domain.Enums;

namespace Core.Application.Features.Notification.Queries;

/// <summary>
/// Get paginated notifications for a user.
/// </summary>
public sealed record GetNotificationsQuery(
    Guid UserId,
    int Page = 1,
    int PageSize = 20,
    bool? IsRead = null,
    NotificationCategory? Category = null
) : IQuery<Result<NotificationListResponse>>;

/// <summary>
/// Get unread notification count for the bell badge.
/// </summary>
public sealed record GetUnreadCountQuery(Guid UserId) : IQuery<Result<UnreadCountResponse>>;

/// <summary>
/// Get notification preferences for a user.
/// </summary>
public sealed record GetPreferencesQuery(Guid UserId)
    : IQuery<Result<IReadOnlyList<NotificationPreferenceResponse>>>;
