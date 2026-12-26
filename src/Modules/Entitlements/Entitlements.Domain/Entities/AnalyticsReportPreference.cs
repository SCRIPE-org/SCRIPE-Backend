// FENCE: Future Analytics
namespace Entitlements.Domain.Entities;

/// <summary>
/// Per-user scheduled analytics report preferences.
/// Controls what digest emails an operational user receives and at what cadence.
/// Default cadence is None (opt-in, not opt-out).
/// </summary>
public class AnalyticsReportPreference : AuditableEntity<Guid>
{
    /// <summary>The operational user this preference belongs to.</summary>
    public Guid UserId { get; set; }

    /// <summary>Report delivery cadence. Default: None (no emails).</summary>
    public ReportCadence Cadence { get; set; } = ReportCadence.None;

    /// <summary>Override email address (default: user's primary email).</summary>
    [Core.Domain.Abstractions.AuditRedacted]
    public string Email { get; set; } = string.Empty;

    /// <summary>Include per-tenant revenue breakdown in the report.</summary>
    public bool IncludeTenantBreakdown { get; set; } = true;

    /// <summary>Include cohort retention analysis.</summary>
    public bool IncludeCohortAnalysis { get; set; } = true;

    /// <summary>Include tenant health scores.</summary>
    public bool IncludeHealthScores { get; set; } = true;

    /// <summary>Include revenue forecasting charts.</summary>
    public bool IncludeForecasting { get; set; } = true;

    /// <summary>Currency for the report's monetary values.</summary>
    public string Currency { get; set; } = "USD";

    /// <summary>When the last report was sent to this user.</summary>
    public DateTime? LastSentAt { get; set; }
}

/// <summary>
/// Analytics report delivery cadence.
/// </summary>
public enum ReportCadence
{
    /// <summary>No scheduled reports (default).</summary>
    None = 0,

    /// <summary>Daily digest at 6:00 AM UTC.</summary>
    Daily = 1,

    /// <summary>Weekly digest every Monday at 6:00 AM UTC.</summary>
    Weekly = 2,

    /// <summary>Monthly digest on the 1st at 6:00 AM UTC.</summary>
    Monthly = 3,
}
