namespace Identity.Application.DTOs.Account;

/// <summary>
/// Notification channel preference row for a specific category in /account/notifications.
/// </summary>
/// <param name="Category">Canonical notification category identifier.</param>
/// <param name="DisplayName">Human-readable category display title.</param>
/// <param name="Description">Short explanation of alerts included in this category.</param>
/// <param name="InAppEnabled">Whether in-app delivery is enabled.</param>
/// <param name="EmailEnabled">Whether email delivery is enabled.</param>
/// <param name="SmsEnabled">Whether SMS delivery is enabled.</param>
/// <param name="PushEnabled">Whether push notification delivery is enabled.</param>
/// <param name="IsCriticalLocked">Whether critical security channels cannot be disabled.</param>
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
