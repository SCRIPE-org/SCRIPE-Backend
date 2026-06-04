namespace Compliance.Domain.Enums;

public enum SubjectType
{
    Admin = 0,
    User = 1,
}

public enum ConsentAction
{
    Granted = 0,
    Withdrawn = 1,
}

public enum DsrRequestType
{
    Export = 0,
    Erasure = 1,
    Rectification = 2,
    Restriction = 3,
}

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
