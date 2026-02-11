namespace Core.Application.Options;

/// <summary>
/// Configuration options for audit logging behavior.
/// Bound from appsettings.json section "AuditOptions".
/// </summary>
public class AuditOptions
{
    /// <summary>
    /// Whether to log successful GET requests in the audit trail.
    /// Default: false (production-safe — skips read-only noise).
    /// Set to true in Development for debugging.
    /// </summary>
    public bool LogGetRequests { get; set; } = false;
}
