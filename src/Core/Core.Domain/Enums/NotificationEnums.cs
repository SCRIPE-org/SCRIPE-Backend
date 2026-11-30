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

/// <summary>
/// Delivery lifecycle state of a persisted notification dispatch idempotency record.
/// </summary>
public enum NotificationDispatchStatus
{
    Pending = 0,
    Dispatched = 1,
    Failed = 2,
}
