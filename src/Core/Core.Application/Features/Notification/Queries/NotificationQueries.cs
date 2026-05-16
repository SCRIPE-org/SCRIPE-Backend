using Core.Application.DTOs;
using AstraFlow.Mediator;
using Core.Domain.Enums;
using Core.Application.Common;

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
) : IRequest<Result<NotificationListResponse>>;

/// <summary>
/// Get unread notification count for the bell badge.
/// </summary>
public sealed record GetUnreadCountQuery(Guid UserId) : IRequest<Result<UnreadCountResponse>>;

/// <summary>
/// Get notification preferences for a user.
/// </summary>
public sealed record GetPreferencesQuery(Guid UserId)
    : IRequest<Result<IReadOnlyList<NotificationPreferenceResponse>>>;
