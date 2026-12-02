using Core.Application.DTOs;

namespace Identity.Application.DTOs.Account;

/// <summary>
/// Response DTO for Page 8: /account/notifications (Live Notification Matrix, Quiet Hours &amp; Feed).
/// </summary>
/// <param name="CategoryRules">Per-category channel routing rules.</param>
/// <param name="QuietHoursStart">Quiet hours start window (HH:mm).</param>
/// <param name="QuietHoursEnd">Quiet hours end window (HH:mm).</param>
/// <param name="SecurityAlertsBypassQuietHours">Whether security alerts bypass quiet hours.</param>
/// <param name="UnreadNotificationsCount">Number of unread notifications in the feed.</param>
/// <param name="RecentNotifications">Most recent notification items for the administrator.</param>
/// <param name="QuietHoursEnabled">Whether quiet hours suppression is enabled.</param>
/// <param name="RowVersion">Optimistic concurrency token for the administrator's notification preferences.</param>
public sealed record AccountNotificationsDto(
    IReadOnlyList<AccountNotificationCategoryRuleDto> CategoryRules,
    string QuietHoursStart,
    string QuietHoursEnd,
    bool SecurityAlertsBypassQuietHours,
    int UnreadNotificationsCount,
    IReadOnlyList<NotificationResponse> RecentNotifications,
    bool QuietHoursEnabled = true,
    byte[]? RowVersion = null
);
