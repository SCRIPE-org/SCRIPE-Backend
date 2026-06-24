namespace Compliance.Domain.Enums;

/// <summary>
/// Enumeration defining the Subject Type states.
/// </summary>
public enum SubjectType
{
    Admin = 0,
    User = 1,
}

/// <summary>
/// Enumeration defining the Consent Action states.
/// </summary>
public enum ConsentAction
{
    Granted = 0,
    Withdrawn = 1,
}

/// <summary>
/// Enumeration defining the Dsr Request Type states.
/// </summary>
public enum DsrRequestType
{
    Export = 0,
    Erasure = 1,
    Rectification = 2,
    Restriction = 3,
}

/// <summary>
/// Enumeration defining the Dsr Status states.
/// </summary>
public enum DsrStatus
{
    Pending = 0,
    InReview = 1,
    Approved = 2,
    Processing = 3,
    PartiallyCompleted = 4,
    Completed = 5,
    Rejected = 6,
    Cancelled = 7,
}

/// <summary>
/// Enumeration defining the Retention Category states.
/// </summary>
public enum RetentionCategory
{
    UserProfile = 0,
    AuditLogs = 1,
    LoginHistory = 2,
    Invoices = 3,
    Subscriptions = 4,
    ConsentRecords = 5,
    SessionData = 6,
    AnalyticsData = 7,
}
