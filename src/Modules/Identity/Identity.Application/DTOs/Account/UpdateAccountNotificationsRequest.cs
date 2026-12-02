using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Account;

/// <summary>
/// Request payload for PUT /api/v1/account/notifications.
/// </summary>
/// <param name="CategoryRules">Updated notification channel toggles per category.</param>
/// <param name="QuietHoursStart">Optional quiet hours start time (HH:mm).</param>
/// <param name="QuietHoursEnd">Optional quiet hours end time (HH:mm).</param>
/// <param name="QuietHoursEnabled">Optional toggle enabling or disabling quiet hours.</param>
public sealed record UpdateAccountNotificationsRequest(
    IReadOnlyList<AccountNotificationCategoryRuleDto>? CategoryRules = null,
    [MaxLength(16)] string? QuietHoursStart = null,
    [MaxLength(16)] string? QuietHoursEnd = null,
    bool? QuietHoursEnabled = null
)
{
    /// <summary>Gets or sets the optimistic concurrency token for the notification preferences snapshot.</summary>
    public byte[]? RowVersion { get; set; }
}
