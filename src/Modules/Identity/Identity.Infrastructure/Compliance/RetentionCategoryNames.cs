namespace Identity.Infrastructure.Compliance;

/// <summary>
/// Defines data retention category constants used by identity user anonymization.
/// </summary>
internal static class RetentionCategoryNames
{
    /// <summary>
    /// Retention category covering core user profile PII fields.
    /// </summary>
    internal const string UserProfile = "UserProfile";

    /// <summary>
    /// Retention category covering historical user login records.
    /// </summary>
    internal const string LoginHistory = "LoginHistory";
}
