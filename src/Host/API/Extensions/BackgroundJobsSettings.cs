
using Core.Infrastructure.BackgroundJobs;

namespace API.Extensions;

/// <summary>
/// Background jobs settings from appsettings.json.
/// </summary>
public class BackgroundJobsSettings
{
    public const string SectionName = "BackgroundJobs";

    public bool Enabled { get; set; } = true;
    public string Provider { get; set; } = "";
    public bool UseHangfire { get; set; } = false;
    public int PollingIntervalSeconds { get; set; } = 60;
    public Dictionary<string, RecurringJobSettings> Jobs { get; set; } = new();

    public string ResolvedProvider =>
        !string.IsNullOrEmpty(Provider) ? Provider
        : UseHangfire ? "Hangfire"
        : "Native";
}

/// <summary>
/// Backward-compatible settings for subscription reconciliation.
/// </summary>
public class SubscriptionReconciliationSettings
{
    public const string SectionName = "BackgroundJobs:SubscriptionReconciliation";
    public bool Enabled { get; set; } = true;
    public string CronExpression { get; set; } = "0 2 * * *";
}
