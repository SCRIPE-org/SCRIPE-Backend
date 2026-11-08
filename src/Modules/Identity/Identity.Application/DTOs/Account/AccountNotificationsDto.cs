using System.ComponentModel.DataAnnotations;
using Core.Application.DTOs;

namespace Identity.Application.DTOs.Account;

/// <summary>
/// Notification channel preference row for a specific category in /account/notifications.
/// </summary>
public sealed record AccountNotificationCategoryRuleDto(
    string Category,
    string DisplayName,
    string Description,
    bool InAppEnabled,
    bool EmailEnabled,
    bool SmsEnabled,
    bool PushEnabled,
    bool IsCriticalLocked
);

/// <summary>
/// Response DTO for Page 8: /account/notifications (Live Notification Matrix, Quiet Hours &amp; Feed).
/// </summary>
public sealed record AccountNotificationsDto(
    IReadOnlyList<AccountNotificationCategoryRuleDto> CategoryRules,
    string QuietHoursStart,
    string QuietHoursEnd,
    bool SecurityAlertsBypassQuietHours,
    int UnreadNotificationsCount,
    IReadOnlyList<NotificationResponse> RecentNotifications,
    bool QuietHoursEnabled = true
);

/// <summary>
/// Request payload for PUT /api/v1/account/notifications.
/// </summary>
public sealed record UpdateAccountNotificationsRequest(
    IReadOnlyList<AccountNotificationCategoryRuleDto>? CategoryRules = null,
    [MaxLength(16)] string? QuietHoursStart = null,
    [MaxLength(16)] string? QuietHoursEnd = null,
    bool? QuietHoursEnabled = null
);

/// <summary>
/// Request payload for POST /api/v1/account/notifications/test.
/// </summary>
public sealed record SendTestAccountNotificationRequest(
    [MaxLength(32)] string? Category = "Security"
);
