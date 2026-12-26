using Core.Domain.Enums;

namespace Core.Application.DTOs;

// ─── Push (SignalR) ──────────────────────────────────────────

/// <summary>
/// DTO pushed via SignalR when a new notification arrives.
/// </summary>
public sealed record NotificationPushDto(
    string Id,
    string Title,
    string Body,
    string Type,
    string Category,
    string? ActionUrl,
    DateTime CreatedAt,
    string? TitleEn = null,
    string? TitleAr = null,
    string? BodyEn = null,
    string? BodyAr = null
);

// ─── Responses ───────────────────────────────────────────────

/// <summary>
/// Single notification in a list.
/// </summary>
public sealed record NotificationResponse(
    string Id,
    string Title,
    string Body,
    string Type,
    string Category,
    bool IsRead,
    DateTime? ReadAt,
    string? ActionUrl,
    string? MetadataJson,
    DateTime CreatedAt,
    string? TitleEn = null,
    string? TitleAr = null,
    string? BodyEn = null,
    string? BodyAr = null
);

/// <summary>
/// Paginated notification list.
/// </summary>
public sealed record NotificationListResponse(
    IReadOnlyList<NotificationResponse> Items,
    int TotalCount,
    int PageNumber,
    int PageSize
);

/// <summary>
/// Unread count for the bell badge.
/// </summary>
public sealed record UnreadCountResponse(int Count);

/// <summary>
/// A user's notification preference.
/// </summary>
public sealed record NotificationPreferenceResponse(
    string Id,
    string Channel,
    string Category,
    bool Enabled,
    TimeSpan? QuietHoursStart,
    TimeSpan? QuietHoursEnd
);

// ─── Requests ────────────────────────────────────────────────

/// <summary>
/// Request to send a notification (admin/system use).
/// </summary>
public sealed record SendNotificationRequest(
    string Title,
    string Body,
    NotificationTarget Target,
    string? UserId,
    string? TenantId,
    NotificationType Type = NotificationType.Info,
    NotificationCategory Category = NotificationCategory.General,
    string? ActionUrl = null,
    string? MetadataJson = null
);

/// <summary>
/// Request to update preferences.
/// </summary>
public sealed record UpdatePreferencesRequest(List<PreferenceItem> Preferences);

/// <summary>
/// A single preference update item.
/// </summary>
public sealed record PreferenceItem(
    NotificationChannel Channel,
    NotificationCategory Category,
    bool Enabled,
    TimeSpan? QuietHoursStart = null,
    TimeSpan? QuietHoursEnd = null
);
