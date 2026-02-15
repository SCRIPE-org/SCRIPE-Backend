using System.ComponentModel.DataAnnotations;
using Core.Domain.Enums;

namespace Core.Domain.Entities;

/// <summary>
/// User-level notification delivery preference per channel and category.
/// Allows users to mute specific categories or set quiet hours.
/// </summary>
public class NotificationPreference
{
    public Guid Id { get; set; }

    /// <summary>
    /// The user who owns this preference.
    /// </summary>
    public Guid UserId { get; set; }

    /// <summary>
    /// Delivery channel this preference controls.
    /// </summary>
    public NotificationChannel Channel { get; set; }

    /// <summary>
    /// Category this preference controls.
    /// </summary>
    public NotificationCategory Category { get; set; }

    /// <summary>
    /// Whether notifications of this channel+category are enabled.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Optional quiet hours start time (e.g., 22:00).
    /// </summary>
    public TimeSpan? QuietHoursStart { get; set; }

    /// <summary>
    /// Optional quiet hours end time (e.g., 08:00).
    /// </summary>
    public TimeSpan? QuietHoursEnd { get; set; }
}
