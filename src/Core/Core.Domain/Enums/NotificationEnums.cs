namespace Core.Domain.Enums;

/// <summary>
/// Visual severity of a notification.
/// </summary>
public enum NotificationType
{
    Info,
    Success,
    Warning,
    Error,
}

/// <summary>
/// Logical category for grouping and filtering.
/// </summary>
public enum NotificationCategory
{
    General,
    Security,
    System,
    Activity,
}

/// <summary>
/// Delivery channel for notification preferences.
/// </summary>
public enum NotificationChannel
{
    InApp,
    Email,
    SMS,
    Push,
}

/// <summary>
/// Target audience for a notification.
/// </summary>
public enum NotificationTarget
{
    User,
    Role,
    Tenant,
    Broadcast,
}
