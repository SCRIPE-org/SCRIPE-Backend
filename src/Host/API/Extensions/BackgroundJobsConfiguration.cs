using Core.Infrastructure.BackgroundJobs;
using Compliance.Infrastructure.BackgroundJobs;
using Entitlements.Infrastructure.BackgroundJobs;
using Entitlements.Infrastructure.Services;
using Hangfire;
using Hangfire.Dashboard;
using Hangfire.MemoryStorage;
using Hangfire.SqlServer;
using Quartz;

namespace API.Extensions;

// ═══════════════════════════════════════════════════════════════
//  SETTINGS CLASSES
// ═══════════════════════════════════════════════════════════════

/// <summary>
/// Background jobs settings from appsettings.json.
///
/// <code>
/// "BackgroundJobs": {
///     "Enabled": true,
///     "Provider": "Hangfire",  // "Native" | "Hangfire" | "Quartz"
///     "PollingIntervalSeconds": 60,
///     "SoftDeleteCleanup": { ... },
///     "Jobs": {
///       "entitlements-trial-notification":                  { "Enabled": true, "CronExpression": "0 3 * * *" },
///       "entitlements-dunning-notification":                 { "Enabled": true, "CronExpression": "0 4 * * *" },
///       "entitlements-edition-rollout":                      { "Enabled": true, "CronExpression": "*/5 * * * *" },
///       "entitlements-subscription-reconciliation":          { "Enabled": true, "CronExpression": "0 2 * * *" },
///       "entitlements-user-subscription-reconciliation":     { "Enabled": true, "CronExpression": "0 5 * * *" },
///       "entitlements-analytics-snapshot":                    { "Enabled": true, "CronExpression": "0 3 * * *" },
///       "entitlements-tenant-health-score":                   { "Enabled": true, "CronExpression": "0 4 * * *" },
///       "entitlements-analytics-report":                      { "Enabled": true, "CronExpression": "0 6 * * *" },
///
///       // ── Post-Billing Commission System (PayPal / Paymob) ──
///       // entitlements-commission-invoicing: 1st of month 02:00 UTC — rolls up unbilled commissions
///       "entitlements-commission-invoicing":                  { "Enabled": true, "CronExpression": "0 2 1 * *" },
///       // entitlements-commission-auto-charge: daily 06:00 UTC — retries + threshold trigger
///       "entitlements-commission-auto-charge":                { "Enabled": true, "CronExpression": "0 6 * * *" },
///       // entitlements-paymob-recurring-billing: daily 04:00 UTC — charges saved Paymob tokens
///       "entitlements-paymob-recurring-billing":              { "Enabled": true, "CronExpression": "0 4 * * *" }
///     }
/// }
/// </code>
/// </summary>
public class BackgroundJobsSettings
{
    public const string SectionName = "BackgroundJobs";

    /// <summary>Master toggle — enable/disable all background jobs.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Provider to use: "Native", "Hangfire", or "Quartz".
    /// Native = built-in IHostedService (no persistence, dev/testing).
    /// Hangfire = production-grade with dashboard and DB persistence.
    /// Quartz = enterprise scheduler with clustering and DB persistence.
    /// </summary>
    public string Provider { get; set; } = "Native";

    /// <summary>Backward compat — if true and Provider is empty, defaults to Hangfire.</summary>
    public bool UseHangfire { get; set; } = false;

    /// <summary>Polling interval in seconds for Native provider tick loop.</summary>
    public int PollingIntervalSeconds { get; set; } = 60;

    /// <summary>
    /// Per-job settings overrides. Key = JobId (e.g., "entitlements-dunning-notification").
    /// Values override the job's hardcoded defaults.
    /// </summary>
    public Dictionary<string, RecurringJobSettings> Jobs { get; set; } = new();

    /// <summary>Resolve the effective provider, honoring backward compatibility.</summary>
    public string ResolvedProvider =>
        !string.IsNullOrEmpty(Provider) ? Provider
        : UseHangfire ? "Hangfire"
        : "Native";
}

/// <summary>Subscription reconciliation / expiration job settings (backward compat).</summary>
public class SubscriptionReconciliationSettings
{
    public const string SectionName = "BackgroundJobs:SubscriptionReconciliation";
    public bool Enabled { get; set; } = true;
    public string CronExpression { get; set; } = "0 2 * * *";
}

// ═══════════════════════════════════════════════════════════════
//  MAIN CONFIGURATION
// ═══════════════════════════════════════════════════════════════

/// <summary>
/// Multi-provider background jobs configuration.
///
/// Supported providers:
///   • Native  — .NET BackgroundService + timer (zero deps, in-process)
///   • Hangfire — DB-backed with dashboard (production-grade)
///   • Quartz  — Enterprise scheduler with clustering (Quartz.NET)
///
/// All jobs implement IAutoRegisteredJob with hardcoded defaults.
/// Settings are overridable from appsettings.json under "BackgroundJobs:Jobs:{JobId}".
///
/// Switch provider via appsettings: "BackgroundJobs:Provider": "Native" | "Hangfire" | "Quartz"
/// </summary>
public static class BackgroundJobsConfiguration
{
    // ─────────────────────────────────────────────────────
    //  DI REGISTRATION  (called in Program.cs builder)
    // ─────────────────────────────────────────────────────

    [Obsolete]
    public static IServiceCollection AddBackgroundJobsConfiguration(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        var settings =
            configuration
                .GetSection(BackgroundJobsSettings.SectionName)
                .Get<BackgroundJobsSettings>()
            ?? new BackgroundJobsSettings();

        services.AddSingleton(settings);

        if (!settings.Enabled)
            return services;

        var provider = settings.ResolvedProvider;

        // ── Register module jobs (shared across all providers) ──
        RegisterModuleJobs(services, configuration);

        // ── Provider-specific setup ──
        switch (provider.ToLowerInvariant())
        {
            case "hangfire":
                ConfigureHangfire(services, configuration);
                break;

            case "quartz":
                ConfigureQuartz(services, configuration);
                break;

            case "native":
            default:
                ConfigureNative(services);
                break;
        }

        return services;
    }

    // ─────────────────────────────────────────────────────
    //  RECURRING JOB REGISTRATION  (called after app.Build())
    // ─────────────────────────────────────────────────────

    /// <summary>
    /// Register recurring jobs with the active provider.
    /// For Hangfire: registers via RecurringJob.AddOrUpdate.
    /// For Quartz: jobs are registered during ConfigureQuartz via IServiceCollectionQuartzConfigurator.
    /// For Native: NativeRecurringJobService discovers IAutoRegisteredJob at runtime.
    /// </summary>
    public static void RegisterRecurringJobs(
        this IApplicationBuilder app,
        IConfiguration configuration
    )
    {
        var settings =
            configuration
                .GetSection(BackgroundJobsSettings.SectionName)
                .Get<BackgroundJobsSettings>()
            ?? new BackgroundJobsSettings();

        if (!settings.Enabled)
            return;

        var provider = settings.ResolvedProvider;

        // Only Hangfire needs explicit job registration at startup.
        // Native discovers jobs at runtime; Quartz registers during DI setup.
        if (!provider.Equals("Hangfire", StringComparison.OrdinalIgnoreCase))
            return;

        RegisterHangfireRecurringJobs(configuration, settings);
    }

    // ─────────────────────────────────────────────────────
    //  MIDDLEWARE  (Hangfire dashboard)
    // ─────────────────────────────────────────────────────

    public static IApplicationBuilder UseBackgroundJobsConfiguration(
        this IApplicationBuilder app,
        IConfiguration configuration
    )
    {
        var settings =
            configuration
                .GetSection(BackgroundJobsSettings.SectionName)
                .Get<BackgroundJobsSettings>()
            ?? new BackgroundJobsSettings();

        if (!settings.Enabled)
            return app;

        var provider = settings.ResolvedProvider;

        if (provider.Equals("Hangfire", StringComparison.OrdinalIgnoreCase))
        {
            app.UseHangfireDashboard(
                "/hangfire",
                new DashboardOptions
                {
                    Authorization = [new HangfireDashboardAuthorizationFilter()],
                    DashboardTitle = $"{configuration["Branding:PlatformName"] ?? "NEXORA"} Background Jobs",
                    DisplayStorageConnectionString = false,
                }
            );
        }

        return app;
    }

    // ═══════════════════════════════════════════════════════════
    //  SHARED HELPER: Resolve effective settings for a job
    // ═══════════════════════════════════════════════════════════

    /// <summary>
    /// Resolve effective job settings with priority chain:
    ///   1. appsettings.json "BackgroundJobs:Jobs:{jobId}" overrides
    ///   2. Fall back to job's hardcoded defaults
    /// </summary>
    private static (bool Enabled, string CronExpression) ResolveJobSettings(
        BackgroundJobsSettings settings,
        string jobId,
        bool defaultEnabled,
        string defaultCron)
    {
        if (settings.Jobs.TryGetValue(jobId, out var jobOverride))
        {
            return (
                Enabled: jobOverride.Enabled ?? defaultEnabled,
                CronExpression: jobOverride.CronExpression ?? defaultCron
            );
        }
        return (defaultEnabled, defaultCron);
    }

    /// <summary>
    /// Convert 5-field standard CRON to 6-field Quartz format.
    /// Quartz requires seconds field. Standard CRON "0 3 * * *" → Quartz "0 0 3 * * ?"
    /// </summary>
    private static string ToQuartzCron(string standardCron)
    {
        var parts = standardCron.Split(' ');
        if (parts.Length == 5)
        {
            // Standard: min hour day month dow → Quartz: sec min hour day month dow
            return $"0 {parts[0]} {parts[1]} {parts[2]} {parts[3]} ?";
        }
        // Already 6/7-field Quartz format
        return standardCron;
    }

    // ═══════════════════════════════════════════════════════════
    //  PRIVATE: Provider Setup Methods
    // ═══════════════════════════════════════════════════════════

    /// <summary>Register module-specific job classes in DI (shared by all providers).</summary>
    private static void RegisterModuleJobs(
        IServiceCollection services,
        IConfiguration configuration
    )
    {
        // Shared SoftDeleteCleanupOptions
        services.Configure<SoftDeleteCleanupOptions>(
            configuration.GetSection(SoftDeleteCleanupOptions.SectionName)
        );

        var moduleName = Environment.GetEnvironmentVariable("MODULE_NAME") ?? "";

        // Identity module jobs
        var identityLoaded =
            string.IsNullOrEmpty(moduleName)
            || moduleName.Equals("Identity", StringComparison.OrdinalIgnoreCase);
        if (identityLoaded)
        {
            services.AddScoped<Identity.Infrastructure.BackgroundJobs.IdentitySoftDeleteCleanupJob>();
        }

        // Entitlements module jobs
        var entitlementsLoaded =
            string.IsNullOrEmpty(moduleName)
            || moduleName.Equals("Entitlements", StringComparison.OrdinalIgnoreCase);
        if (entitlementsLoaded)
        {
            services.AddScoped<EntitlementsSoftDeleteCleanupJob>();
            services.AddScoped<SubscriptionReconciliationJob>();
            services.AddScoped<TrialNotificationJob>();
            services.AddScoped<DunningNotificationJob>();
            services.AddScoped<EditionRolloutJob>();
            services.AddScoped<UserSubscriptionReconciliationJob>();

            // ── Post-Billing Commission System ──
            services.AddScoped<CommissionInvoicingJob>();
            services.AddScoped<CommissionAutoChargeJob>();
            services.AddScoped<PaymobRecurringBillingJob>();

            // Register all IAutoRegisteredJob implementations for Native provider discovery
            services.AddScoped<IAutoRegisteredJob>(sp =>
                sp.GetRequiredService<SubscriptionReconciliationJob>()
            );
            services.AddScoped<IAutoRegisteredJob>(sp =>
                sp.GetRequiredService<TrialNotificationJob>()
            );
            services.AddScoped<IAutoRegisteredJob>(sp =>
                sp.GetRequiredService<DunningNotificationJob>()
            );
            services.AddScoped<IAutoRegisteredJob>(sp =>
                sp.GetRequiredService<EditionRolloutJob>()
            );
            services.AddScoped<IAutoRegisteredJob>(sp =>
                sp.GetRequiredService<UserSubscriptionReconciliationJob>()
            );
            services.AddScoped<IAutoRegisteredJob>(sp =>
                sp.GetRequiredService<AnalyticsSnapshotJob>()
            );
            services.AddScoped<IAutoRegisteredJob>(sp =>
                sp.GetRequiredService<TenantHealthScoreJob>()
            );
            services.AddScoped<IAutoRegisteredJob>(sp =>
                sp.GetRequiredService<AnalyticsReportJob>()
            );

            // ── Commission jobs: IAutoRegisteredJob (Native discovery) ──
            services.AddScoped<IAutoRegisteredJob>(sp =>
                sp.GetRequiredService<CommissionInvoicingJob>()
            );
            services.AddScoped<IAutoRegisteredJob>(sp =>
                sp.GetRequiredService<CommissionAutoChargeJob>()
            );
            services.AddScoped<IAutoRegisteredJob>(sp =>
                sp.GetRequiredService<PaymobRecurringBillingJob>()
            );
        }

        // Compliance module jobs
        // NOTE: AddScoped<> registrations for compliance jobs live in
        // Compliance.Infrastructure.DependencyInjection.AddComplianceModule() where the
        // DbContext and repository dependencies are already registered.
        // Here we only register IAutoRegisteredJob factory delegates for Native provider discovery.
        var complianceLoaded =
            string.IsNullOrEmpty(moduleName)
            || moduleName.Equals("Compliance", StringComparison.OrdinalIgnoreCase);
        if (complianceLoaded)
        {
            // IAutoRegisteredJob registrations for Native provider discovery
            services.AddScoped<IAutoRegisteredJob>(sp =>
                sp.GetRequiredService<DsrExecutionJob>()
            );
            services.AddScoped<IAutoRegisteredJob>(sp =>
                sp.GetRequiredService<DsrEscalationJob>()
            );
            services.AddScoped<IAutoRegisteredJob>(sp =>
                sp.GetRequiredService<DsrExportCleanupJob>()
            );
            services.AddScoped<IAutoRegisteredJob>(sp =>
                sp.GetRequiredService<RetentionEnforcementJob>()
            );
            services.AddScoped<IAutoRegisteredJob>(sp =>
                sp.GetRequiredService<ConsentExpiryJob>()
            );
        }
    }

    // ── NATIVE ──

    private static void ConfigureNative(IServiceCollection services)
    {
        // NativeRecurringJobService is a BackgroundService that runs a timer loop
        // and discovers all IAutoRegisteredJob implementations from DI.
        // It reads config overrides from BackgroundJobs:Jobs:{JobId} automatically.
        services.AddHostedService<NativeRecurringJobService>();
    }

    // ── HANGFIRE ──

    private static void ConfigureHangfire(IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetValue<string>("Database:ConnectionString");
        var dbProvider = configuration.GetValue<string>("Database:Provider") ?? "SqlServer";

        if (
            dbProvider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrEmpty(connectionString)
        )
        {
            services.AddHangfire(config =>
                config
                    .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
                    .UseSimpleAssemblyNameTypeSerializer()
                    .UseRecommendedSerializerSettings()
                    .UseSqlServerStorage(
                        connectionString,
                        new SqlServerStorageOptions
                        {
                            CommandBatchMaxTimeout = TimeSpan.FromMinutes(5),
                            SlidingInvisibilityTimeout = TimeSpan.FromMinutes(5),
                            QueuePollInterval = TimeSpan.Zero,
                            UseRecommendedIsolationLevel = true,
                            DisableGlobalLocks = true,
                            SchemaName = "HangFire",
                        }
                    )
            );
        }
        else
        {
            // Fallback to in-memory for non-SqlServer (Oracle, PostgreSQL, etc.)
            services.AddHangfire(config =>
                config
                    .UseSimpleAssemblyNameTypeSerializer()
                    .UseRecommendedSerializerSettings()
                    .UseMemoryStorage()
            );
        }

        services.AddHangfireServer(options =>
        {
            options.WorkerCount = Environment.ProcessorCount * 2;
            options.Queues = ["default", "emails", "critical"];
        });
    }

    /// <summary>
    /// Register all recurring jobs with Hangfire, reading settings from config with fallback defaults.
    /// </summary>
    private static void RegisterHangfireRecurringJobs(
        IConfiguration configuration,
        BackgroundJobsSettings settings)
    {
        var moduleName = Environment.GetEnvironmentVariable("MODULE_NAME") ?? "";

        // ── Soft-Delete Cleanup ──
        var cleanupOptions =
            configuration
                .GetSection(SoftDeleteCleanupOptions.SectionName)
                .Get<SoftDeleteCleanupOptions>()
            ?? new SoftDeleteCleanupOptions();

        if (cleanupOptions.Enabled)
        {
            var identityLoaded =
                string.IsNullOrEmpty(moduleName)
                || moduleName.Equals("Identity", StringComparison.OrdinalIgnoreCase);
            if (identityLoaded)
            {
                RecurringJob.AddOrUpdate<Identity.Infrastructure.BackgroundJobs.IdentitySoftDeleteCleanupJob>(
                    "identity-soft-delete-cleanup",
                    job => job.ExecuteAsync(CancellationToken.None),
                    cleanupOptions.CronExpression,
                    new RecurringJobOptions
                    {
                        TimeZone = TimeZoneInfo.Local,
                        MisfireHandling = MisfireHandlingMode.Relaxed,
                    }
                );
            }

            var entitlementsLoaded =
                string.IsNullOrEmpty(moduleName)
                || moduleName.Equals("Entitlements", StringComparison.OrdinalIgnoreCase);
            if (entitlementsLoaded)
            {
                RecurringJob.AddOrUpdate<EntitlementsSoftDeleteCleanupJob>(
                    "entitlements-soft-delete-cleanup",
                    job => job.ExecuteAsync(CancellationToken.None),
                    cleanupOptions.CronExpression,
                    new RecurringJobOptions
                    {
                        TimeZone = TimeZoneInfo.Local,
                        MisfireHandling = MisfireHandlingMode.Relaxed,
                    }
                );
            }
        }

        // ── Entitlements Module Auto-Registered Jobs ──
        var entModuleLoaded =
            string.IsNullOrEmpty(moduleName)
            || moduleName.Equals("Entitlements", StringComparison.OrdinalIgnoreCase);

        if (entModuleLoaded)
        {
            // Subscription Reconciliation (backward compat: reads from dedicated section first)
            var subRecon =
                configuration
                    .GetSection(SubscriptionReconciliationSettings.SectionName)
                    .Get<SubscriptionReconciliationSettings>()
                ?? new SubscriptionReconciliationSettings();

            var (reconEnabled, reconCron) = ResolveJobSettings(
                settings,
                "entitlements-subscription-reconciliation",
                subRecon.Enabled,
                subRecon.CronExpression);

            if (reconEnabled)
            {
                RecurringJob.AddOrUpdate<SubscriptionReconciliationJob>(
                    "entitlements-subscription-reconciliation",
                    job => job.ExecuteAsync(CancellationToken.None),
                    reconCron,
                    new RecurringJobOptions
                    {
                        TimeZone = TimeZoneInfo.Utc,
                        MisfireHandling = MisfireHandlingMode.Relaxed,
                    }
                );
            }

            // Trial Notification
            var (trialEnabled, trialCron) = ResolveJobSettings(
                settings, "entitlements-trial-notification", true, "0 3 * * *");
            if (trialEnabled)
            {
                RecurringJob.AddOrUpdate<TrialNotificationJob>(
                    "entitlements-trial-notification",
                    job => job.ExecuteAsync(CancellationToken.None),
                    trialCron,
                    new RecurringJobOptions
                    {
                        TimeZone = TimeZoneInfo.Utc,
                        MisfireHandling = MisfireHandlingMode.Relaxed,
                    }
                );
            }

            // Dunning Notification
            var (dunningEnabled, dunningCron) = ResolveJobSettings(
                settings, "entitlements-dunning-notification", true, "0 4 * * *");
            if (dunningEnabled)
            {
                RecurringJob.AddOrUpdate<DunningNotificationJob>(
                    "entitlements-dunning-notification",
                    job => job.ExecuteAsync(CancellationToken.None),
                    dunningCron,
                    new RecurringJobOptions
                    {
                        TimeZone = TimeZoneInfo.Utc,
                        MisfireHandling = MisfireHandlingMode.Relaxed,
                    }
                );
            }

            // Edition Rollout
            var (rolloutEnabled, rolloutCron) = ResolveJobSettings(
                settings, "entitlements-edition-rollout", true, "*/5 * * * *");
            if (rolloutEnabled)
            {
                RecurringJob.AddOrUpdate<EditionRolloutJob>(
                    "entitlements-edition-rollout",
                    job => job.ExecuteAsync(CancellationToken.None),
                    rolloutCron,
                    new RecurringJobOptions
                    {
                        TimeZone = TimeZoneInfo.Utc,
                        MisfireHandling = MisfireHandlingMode.Relaxed,
                    }
                );
            }

            // User Subscription Reconciliation (Tier 2: Trial→Active, Active→Expired, AutoRenew)
            var (userSubReconEnabled, userSubReconCron) = ResolveJobSettings(
                settings, "entitlements-user-subscription-reconciliation", true, "0 5 * * *");
            if (userSubReconEnabled)
            {
                RecurringJob.AddOrUpdate<UserSubscriptionReconciliationJob>(
                    "entitlements-user-subscription-reconciliation",
                    job => job.ExecuteAsync(CancellationToken.None),
                    userSubReconCron,
                    new RecurringJobOptions
                    {
                        TimeZone = TimeZoneInfo.Utc,
                        MisfireHandling = MisfireHandlingMode.Relaxed,
                    }
                );
            }

            // Analytics Snapshot (3:00 AM UTC)
            var (snapshotEnabled, snapshotCron) = ResolveJobSettings(
                settings, "entitlements-analytics-snapshot", true, "0 3 * * *");
            if (snapshotEnabled)
            {
                RecurringJob.AddOrUpdate<AnalyticsSnapshotJob>(
                    "entitlements-analytics-snapshot",
                    job => job.ExecuteAsync(CancellationToken.None),
                    snapshotCron,
                    new RecurringJobOptions
                    {
                        TimeZone = TimeZoneInfo.Utc,
                        MisfireHandling = MisfireHandlingMode.Relaxed,
                    }
                );
            }

            // Tenant Health Score (4:00 AM UTC — after snapshot job)
            var (healthEnabled, healthCron) = ResolveJobSettings(
                settings, "entitlements-tenant-health-score", true, "0 4 * * *");
            if (healthEnabled)
            {
                RecurringJob.AddOrUpdate<TenantHealthScoreJob>(
                    "entitlements-tenant-health-score",
                    job => job.ExecuteAsync(CancellationToken.None),
                    healthCron,
                    new RecurringJobOptions
                    {
                        TimeZone = TimeZoneInfo.Utc,
                        MisfireHandling = MisfireHandlingMode.Relaxed,
                    }
                );
            }

            // Analytics Report (6:00 AM UTC — after health scores computed)
            var (reportEnabled, reportCron) = ResolveJobSettings(
                settings, "entitlements-analytics-report", true, "0 6 * * *");
            if (reportEnabled)
            {
                RecurringJob.AddOrUpdate<AnalyticsReportJob>(
                    "entitlements-analytics-report",
                    job => job.ExecuteAsync(CancellationToken.None),
                    reportCron,
                    new RecurringJobOptions
                    {
                        TimeZone = TimeZoneInfo.Utc,
                        MisfireHandling = MisfireHandlingMode.Relaxed,
                    }
                );
            }

            // ── Commission Invoicing (1st of month at 02:00 UTC) ──
            // Critical: must not overlap with subscription reconciliation (02:30 AM).
            // MisfireHandling.Ignorable: if server was down on the 1st, next run is the 1st of next month.
            var (commInvEnabled, commInvCron) = ResolveJobSettings(
                settings, "entitlements-commission-invoicing", true, "0 2 1 * *");
            if (commInvEnabled)
            {
                RecurringJob.AddOrUpdate<CommissionInvoicingJob>(
                    "entitlements-commission-invoicing",
                    job => job.ExecuteAsync(CancellationToken.None),
                    commInvCron,
                    new RecurringJobOptions
                    {
                        TimeZone = TimeZoneInfo.Utc,
                        MisfireHandling = MisfireHandlingMode.Ignorable, // Skip missed month-start runs
                    }
                );
            }

            // ── Commission Auto-Charge Retry + Threshold Check (daily 06:00 UTC) ──
            // Runs after all other billing jobs to pick up any failures.
            var (commChargeEnabled, commChargeCron) = ResolveJobSettings(
                settings, "entitlements-commission-auto-charge", true, "0 6 * * *");
            if (commChargeEnabled)
            {
                RecurringJob.AddOrUpdate<CommissionAutoChargeJob>(
                    "entitlements-commission-auto-charge",
                    job => job.ExecuteAsync(CancellationToken.None),
                    commChargeCron,
                    new RecurringJobOptions
                    {
                        TimeZone = TimeZoneInfo.Utc,
                        MisfireHandling = MisfireHandlingMode.Relaxed,
                    }
                );
            }

            // ── Paymob Recurring Billing (daily 04:00 UTC) ──
            // Runs before auto-charge job (04:00 vs 06:00) so new transactions are
            // visible to the threshold check within the same daily cycle.
            var (paymobReccEnabled, paymobReccCron) = ResolveJobSettings(
                settings, "entitlements-paymob-recurring-billing", true, "0 4 * * *");
            if (paymobReccEnabled)
            {
                RecurringJob.AddOrUpdate<PaymobRecurringBillingJob>(
                    "entitlements-paymob-recurring-billing",
                    job => job.ExecuteAsync(CancellationToken.None),
                    paymobReccCron,
                    new RecurringJobOptions
                    {
                        TimeZone = TimeZoneInfo.Utc,
                        MisfireHandling = MisfireHandlingMode.Relaxed,
                    }
                );
            }
        }

        // \u2500\u2500 Compliance Module Jobs (Hangfire) \u2500\u2500
        var compModuleLoaded =
            string.IsNullOrEmpty(moduleName)
            || moduleName.Equals("Compliance", StringComparison.OrdinalIgnoreCase);

        if (compModuleLoaded)
        {
            // Soft-Delete Cleanup (shares global SoftDeleteCleanup schedule)
            if (cleanupOptions.Enabled)
            {
                RecurringJob.AddOrUpdate<ComplianceSoftDeleteCleanupJob>(
                    "compliance-soft-delete-cleanup",
                    job => job.ExecuteAsync(CancellationToken.None),
                    cleanupOptions.CronExpression,
                    new RecurringJobOptions
                    {
                        TimeZone = TimeZoneInfo.Utc,
                        MisfireHandling = MisfireHandlingMode.Relaxed,
                    }
                );
            }

            // DSR Execution (every 15 min)
            var (dsrExecEnabled, dsrExecCron) = ResolveJobSettings(
                settings, "compliance-dsr-execution", true, "*/15 * * * *");
            if (dsrExecEnabled)
            {
                RecurringJob.AddOrUpdate<DsrExecutionJob>(
                    "compliance-dsr-execution",
                    job => job.ExecuteAsync(CancellationToken.None),
                    dsrExecCron,
                    new RecurringJobOptions
                    {
                        TimeZone = TimeZoneInfo.Utc,
                        MisfireHandling = MisfireHandlingMode.Ignorable,
                    }
                );
            }

            // DSR Escalation (daily 08:00 UTC)
            var (dsrEscEnabled, dsrEscCron) = ResolveJobSettings(
                settings, "compliance-dsr-escalation", true, "0 8 * * *");
            if (dsrEscEnabled)
            {
                RecurringJob.AddOrUpdate<DsrEscalationJob>(
                    "compliance-dsr-escalation",
                    job => job.ExecuteAsync(CancellationToken.None),
                    dsrEscCron,
                    new RecurringJobOptions
                    {
                        TimeZone = TimeZoneInfo.Utc,
                        MisfireHandling = MisfireHandlingMode.Relaxed,
                    }
                );
            }

            // DSR Export Cleanup (daily 01:00 UTC)
            var (dsrCleanEnabled, dsrCleanCron) = ResolveJobSettings(
                settings, "compliance-dsr-export-cleanup", true, "0 1 * * *");
            if (dsrCleanEnabled)
            {
                RecurringJob.AddOrUpdate<DsrExportCleanupJob>(
                    "compliance-dsr-export-cleanup",
                    job => job.ExecuteAsync(CancellationToken.None),
                    dsrCleanCron,
                    new RecurringJobOptions
                    {
                        TimeZone = TimeZoneInfo.Utc,
                        MisfireHandling = MisfireHandlingMode.Relaxed,
                    }
                );
            }

            // Retention Enforcement (daily 02:00 UTC)
            var (retentionEnabled, retentionCron) = ResolveJobSettings(
                settings, "compliance-retention-enforcement", true, "0 2 * * *");
            if (retentionEnabled)
            {
                RecurringJob.AddOrUpdate<RetentionEnforcementJob>(
                    "compliance-retention-enforcement",
                    job => job.ExecuteAsync(CancellationToken.None),
                    retentionCron,
                    new RecurringJobOptions
                    {
                        TimeZone = TimeZoneInfo.Utc,
                        MisfireHandling = MisfireHandlingMode.Relaxed,
                    }
                );
            }

            // Consent Expiry (weekly Sunday 03:00 UTC)
            var (consentExpEnabled, consentExpCron) = ResolveJobSettings(
                settings, "compliance-consent-expiry", true, "0 3 * * 0");
            if (consentExpEnabled)
            {
                RecurringJob.AddOrUpdate<ConsentExpiryJob>(
                    "compliance-consent-expiry",
                    job => job.ExecuteAsync(CancellationToken.None),
                    consentExpCron,
                    new RecurringJobOptions
                    {
                        TimeZone = TimeZoneInfo.Utc,
                        MisfireHandling = MisfireHandlingMode.Relaxed,
                    }
                );
            }
        }
        // ── Deferred Email Processing ──
        RecurringJob.AddOrUpdate<Core.Infrastructure.Services.EmailJobProcessor>(
            "process-pending-deferred-emails",
            processor => processor.ProcessPendingEmailsAsync(),
            "*/30 * * * * *",
            new RecurringJobOptions
            {
                TimeZone = TimeZoneInfo.Utc,
                MisfireHandling = MisfireHandlingMode.Ignorable,
            }
        );
    }

    // ── QUARTZ.NET ──

    [Obsolete]
    private static void ConfigureQuartz(IServiceCollection services, IConfiguration configuration)
    {
        var moduleName = Environment.GetEnvironmentVariable("MODULE_NAME") ?? "";
        var settings =
            configuration
                .GetSection(BackgroundJobsSettings.SectionName)
                .Get<BackgroundJobsSettings>()
            ?? new BackgroundJobsSettings();

        services.AddQuartz(q =>
        {
            q.UseMicrosoftDependencyInjectionJobFactory();

            // ── Register each recurring job as a Quartz trigger ──

            // Soft-Delete Cleanup
            var cleanupOptions =
                configuration
                    .GetSection(SoftDeleteCleanupOptions.SectionName)
                    .Get<SoftDeleteCleanupOptions>()
                ?? new SoftDeleteCleanupOptions();

            if (cleanupOptions.Enabled)
            {
                var identityLoaded =
                    string.IsNullOrEmpty(moduleName)
                    || moduleName.Equals("Identity", StringComparison.OrdinalIgnoreCase);
                if (identityLoaded)
                {
                    RegisterQuartzJob<Identity.Infrastructure.BackgroundJobs.IdentitySoftDeleteCleanupJob>(
                        q,
                        "identity-soft-delete-cleanup",
                        ToQuartzCron(cleanupOptions.CronExpression)
                    );
                }

                var entitlementsLoaded =
                    string.IsNullOrEmpty(moduleName)
                    || moduleName.Equals("Entitlements", StringComparison.OrdinalIgnoreCase);
                if (entitlementsLoaded)
                {
                    RegisterQuartzJob<EntitlementsSoftDeleteCleanupJob>(
                        q,
                        "entitlements-soft-delete-cleanup",
                        ToQuartzCron(cleanupOptions.CronExpression)
                    );
                }
            }

            // Entitlements module IAutoRegisteredJob jobs
            var entModuleLoaded =
                string.IsNullOrEmpty(moduleName)
                || moduleName.Equals("Entitlements", StringComparison.OrdinalIgnoreCase);

            if (entModuleLoaded)
            {
                // Subscription Reconciliation
                var subRecon =
                    configuration
                        .GetSection(SubscriptionReconciliationSettings.SectionName)
                        .Get<SubscriptionReconciliationSettings>()
                    ?? new SubscriptionReconciliationSettings();

                var (reconEnabled, reconCron) = ResolveJobSettings(
                    settings, "entitlements-subscription-reconciliation",
                    subRecon.Enabled, subRecon.CronExpression);
                if (reconEnabled)
                {
                    RegisterQuartzJob<SubscriptionReconciliationJob>(
                        q, "entitlements-subscription-reconciliation", ToQuartzCron(reconCron));
                }

                // Trial Notification
                var (trialEnabled, trialCron) = ResolveJobSettings(
                    settings, "entitlements-trial-notification", true, "0 3 * * *");
                if (trialEnabled)
                {
                    RegisterQuartzJob<TrialNotificationJob>(
                        q, "entitlements-trial-notification", ToQuartzCron(trialCron));
                }

                // Dunning Notification
                var (dunningEnabled, dunningCron) = ResolveJobSettings(
                    settings, "entitlements-dunning-notification", true, "0 4 * * *");
                if (dunningEnabled)
                {
                    RegisterQuartzJob<DunningNotificationJob>(
                        q, "entitlements-dunning-notification", ToQuartzCron(dunningCron));
                }

                // Edition Rollout
                var (rolloutEnabled, rolloutCron) = ResolveJobSettings(
                    settings, "entitlements-edition-rollout", true, "*/5 * * * *");
                if (rolloutEnabled)
                {
                    RegisterQuartzJob<EditionRolloutJob>(
                        q, "entitlements-edition-rollout", ToQuartzCron(rolloutCron));
                }

                // User Subscription Reconciliation (Tier 2)
                var (userSubReconEnabled, userSubReconCron) = ResolveJobSettings(
                    settings, "entitlements-user-subscription-reconciliation", true, "0 5 * * *");
                if (userSubReconEnabled)
                {
                    RegisterQuartzJob<UserSubscriptionReconciliationJob>(
                        q, "entitlements-user-subscription-reconciliation", ToQuartzCron(userSubReconCron));
                }

                // Analytics Snapshot
                var (snapshotEnabled, snapshotCron) = ResolveJobSettings(
                    settings, "entitlements-analytics-snapshot", true, "0 3 * * *");
                if (snapshotEnabled)
                {
                    RegisterQuartzJob<AnalyticsSnapshotJob>(
                        q, "entitlements-analytics-snapshot", ToQuartzCron(snapshotCron));
                }

                // Tenant Health Score
                var (healthEnabled, healthCron) = ResolveJobSettings(
                    settings, "entitlements-tenant-health-score", true, "0 4 * * *");
                if (healthEnabled)
                {
                    RegisterQuartzJob<TenantHealthScoreJob>(
                        q, "entitlements-tenant-health-score", ToQuartzCron(healthCron));
                }

                // Analytics Report
                var (reportEnabled, reportCron) = ResolveJobSettings(
                    settings, "entitlements-analytics-report", true, "0 6 * * *");
                if (reportEnabled)
                {
                    RegisterQuartzJob<AnalyticsReportJob>(
                        q, "entitlements-analytics-report", ToQuartzCron(reportCron));
                }

                // ── Commission Invoicing (1st of month 02:00 UTC) ──
                var (commInvEnabled, commInvCron) = ResolveJobSettings(
                    settings, "entitlements-commission-invoicing", true, "0 2 1 * *");
                if (commInvEnabled)
                {
                    RegisterQuartzJob<CommissionInvoicingJob>(
                        q, "entitlements-commission-invoicing", ToQuartzCron(commInvCron));
                }

                // ── Commission Auto-Charge + Threshold Check (daily 06:00 UTC) ──
                var (commChargeEnabled, commChargeCron) = ResolveJobSettings(
                    settings, "entitlements-commission-auto-charge", true, "0 6 * * *");
                if (commChargeEnabled)
                {
                    RegisterQuartzJob<CommissionAutoChargeJob>(
                        q, "entitlements-commission-auto-charge", ToQuartzCron(commChargeCron));
                }

                // ── Paymob Recurring Billing (daily 04:00 UTC) ──
                var (paymobReccEnabled, paymobReccCron) = ResolveJobSettings(
                    settings, "entitlements-paymob-recurring-billing", true, "0 4 * * *");
                if (paymobReccEnabled)
                {
                    RegisterQuartzJob<PaymobRecurringBillingJob>(
                        q, "entitlements-paymob-recurring-billing", ToQuartzCron(paymobReccCron));
                }
            }
        });

        // ── Compliance Module Jobs (Quartz) ──
        services.AddQuartz(q =>
        {
            q.UseMicrosoftDependencyInjectionJobFactory();

            var compModuleLoaded =
                string.IsNullOrEmpty(moduleName)
                || moduleName.Equals("Compliance", StringComparison.OrdinalIgnoreCase);

            if (compModuleLoaded)
            {
                var compCleanupOptions =
                    configuration
                        .GetSection(SoftDeleteCleanupOptions.SectionName)
                        .Get<SoftDeleteCleanupOptions>()
                    ?? new SoftDeleteCleanupOptions();

                // Soft-Delete Cleanup
                if (compCleanupOptions.Enabled)
                {
                    RegisterQuartzJob<ComplianceSoftDeleteCleanupJob>(
                        q, "compliance-soft-delete-cleanup",
                        ToQuartzCron(compCleanupOptions.CronExpression));
                }

                // DSR Execution (every 15 min)
                var (dsrExecEnabled, dsrExecCron) = ResolveJobSettings(
                    settings, "compliance-dsr-execution", true, "*/15 * * * *");
                if (dsrExecEnabled)
                {
                    RegisterQuartzJob<DsrExecutionJob>(
                        q, "compliance-dsr-execution", ToQuartzCron(dsrExecCron));
                }

                // DSR Escalation (daily 08:00 UTC)
                var (dsrEscEnabled, dsrEscCron) = ResolveJobSettings(
                    settings, "compliance-dsr-escalation", true, "0 8 * * *");
                if (dsrEscEnabled)
                {
                    RegisterQuartzJob<DsrEscalationJob>(
                        q, "compliance-dsr-escalation", ToQuartzCron(dsrEscCron));
                }

                // DSR Export Cleanup (daily 01:00 UTC)
                var (dsrCleanEnabled, dsrCleanCron) = ResolveJobSettings(
                    settings, "compliance-dsr-export-cleanup", true, "0 1 * * *");
                if (dsrCleanEnabled)
                {
                    RegisterQuartzJob<DsrExportCleanupJob>(
                        q, "compliance-dsr-export-cleanup", ToQuartzCron(dsrCleanCron));
                }

                // Retention Enforcement (daily 02:00 UTC)
                var (retentionEnabled, retentionCron) = ResolveJobSettings(
                    settings, "compliance-retention-enforcement", true, "0 2 * * *");
                if (retentionEnabled)
                {
                    RegisterQuartzJob<RetentionEnforcementJob>(
                        q, "compliance-retention-enforcement", ToQuartzCron(retentionCron));
                }

                // Consent Expiry (weekly Sunday 03:00 UTC)
                var (consentExpEnabled, consentExpCron) = ResolveJobSettings(
                    settings, "compliance-consent-expiry", true, "0 3 * * 0");
                if (consentExpEnabled)
                {
                    RegisterQuartzJob<ConsentExpiryJob>(
                        q, "compliance-consent-expiry", ToQuartzCron(consentExpCron));
                }
            }
        });

        // ── Compliance Module Jobs (Quartz) ── (comment block end)

        // Quartz hosted service runs the scheduler
        services.AddQuartzHostedService(options =>
        {
            options.WaitForJobsToComplete = true;
        });
    }

    /// <summary>
    /// Register a Quartz job+trigger pair for IAutoRegisteredJob types.
    /// Uses QuartzRecurringJobAdapter as the IJob, passing the real job type in JobDataMap.
    /// </summary>
    private static void RegisterQuartzJob<TJob>(
        IServiceCollectionQuartzConfigurator q,
        string jobId,
        string quartzCronExpression
    )
        where TJob : class, IRecurringJob
    {
        var jobKey = new JobKey(jobId, "recurring-jobs");

        q.AddJob<QuartzRecurringJobAdapter>(opts =>
            opts.WithIdentity(jobKey)
                .UsingJobData(
                    QuartzRecurringJobAdapter.JobTypeKey,
                    typeof(TJob).AssemblyQualifiedName!
                )
        );

        q.AddTrigger(opts =>
            opts.ForJob(jobKey)
                .WithIdentity($"{jobId}-trigger", "recurring-triggers")
                .WithCronSchedule(quartzCronExpression)
                .WithDescription($"CRON trigger for {jobId}")
        );
    }
}

// ═══════════════════════════════════════════════════════════════
//  HANGFIRE DASHBOARD AUTH
// ═══════════════════════════════════════════════════════════════

public class HangfireDashboardAuthorizationFilter : IDashboardAuthorizationFilter
{
    public bool Authorize(DashboardContext context)
    {
        var httpContext = context.GetHttpContext();

        if (httpContext.RequestServices.GetService<IWebHostEnvironment>()?.IsDevelopment() == true)
            return true;

        return httpContext.User.Identity?.IsAuthenticated == true
            && httpContext.User.IsInRole("SuperAdmin");
    }
}
