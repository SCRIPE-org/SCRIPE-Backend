namespace Compliance.Domain.Enums;

/// <summary>
/// Defines utility methods and parameters for the Subject Type component within the identity, billing, or system layers.
/// </summary>
public enum SubjectType
{
    User = 0,
    CustomerAccount = 1,
}

/// <summary>
/// Defines utility methods and parameters for the Consent Action component within the identity, billing, or system layers.
/// </summary>
public enum ConsentAction
{
    Granted = 0,
    Withdrawn = 1,
}

/// <summary>
/// Defines utility methods and parameters for the Dsr Request Type component within the identity, billing, or system layers.
/// </summary>
public enum DsrRequestType
{
    Export = 0,
    Erasure = 1,
    Rectification = 2,
    Restriction = 3,
}

/// <summary>
/// Defines utility methods and parameters for the Dsr Status component within the identity, billing, or system layers.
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
/// Defines utility methods and parameters for the Retention Category component within the identity, billing, or system layers.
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

    /// <summary>
    /// Data-subject request records themselves (subject email, requester notes).
    ///
    /// <para>
    /// Added because <c>ComplianceUserDataAnonymizer</c> already contained a working anonymization
    /// branch for these rows, guarded by the string <c>"DSRHistory"</c> — which was never a member of
    /// this enum, so the branch was unreachable. Appended at the end so no existing persisted
    /// <c>RetentionPolicy.Category</c> integer is renumbered.
    /// </para>
    /// </summary>
    DsrRecords = 8,
}
