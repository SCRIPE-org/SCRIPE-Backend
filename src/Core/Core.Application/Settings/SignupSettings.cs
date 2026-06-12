namespace Core.Application.Settings;

/// <summary>
/// Self-service signup flow settings.
/// Bound from appsettings.json "Signup" section.
/// Secrets (SignupSecurity:HmacKey) live in their own section and come from the
/// environment/secret store in production — never the committed file (G6).
/// </summary>
public class SignupSettings
{
    public const string SectionName = "Signup";

    /// <summary>Master switch for the public signup endpoints + saga (G15 startup guard).</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Public frontend origin used to build Stripe success/cancel URLs and email links,
    /// e.g. "http://localhost:3000". The success URL becomes
    /// {FrontendBaseUrl}/signup/finalize?session_id={CHECKOUT_SESSION_ID}.
    /// </summary>
    public string FrontendBaseUrl { get; set; } = "http://localhost:3000";

    /// <summary>SignupSession TTL — AwaitingPayment sessions older than this are reaped.</summary>
    public int PendingTtlHours { get; set; } = 24;

    /// <summary>Orphan tenants (Phase 1 done, no subscription) older than this are compensated.</summary>
    public int OrphanTtlHours { get; set; } = 1;

    /// <summary>Reconciliation sweep cadence — recovers completed checkouts when webhooks were down (R1).</summary>
    public int SweepIntervalMinutes { get; set; } = 15;

    /// <summary>Terminal SignupSessions are hard-deleted after this many days (G3).</summary>
    public int SessionRetentionDays { get; set; } = 7;

    /// <summary>Global daily cap for contact-sales lead submissions.</summary>
    public int LeadDailyCap { get; set; } = 100;

    /// <summary>Sales inbox for lead notifications + the fallback email shown when the cap hits.</summary>
    public string SalesFallbackEmail { get; set; } = "sales@scripe.org";

    /// <summary>Ops inbox for OperationalAlert notifications.</summary>
    public string OpsAlertEmail { get; set; } = "ops@scripe.org";
}
