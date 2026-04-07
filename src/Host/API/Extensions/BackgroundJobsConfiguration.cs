using Core.Infrastructure.BackgroundJobs;
using Entitlements.Infrastructure.BackgroundJobs;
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
///     "PollingIntervalSeconds": 60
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

    /// <summary>Resolve the effective provider, honoring backward compatibility.</summary>
    public string ResolvedProvider =>
        !string.IsNullOrEmpty(Provider) ? Provider
        : UseHangfire ? "Hangfire"
        : "Native";
}

/// <summary>Subscription reconciliation / expiration job settings.</summary>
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
/// Switch via appsettings: "BackgroundJobs:Provider": "Native" | "Hangfire" | "Quartz"
/// </summary>
public static class BackgroundJobsConfiguration
{
    // ─────────────────────────────────────────────────────
    //  DI REGISTRATION  (called in Program.cs builder)
    // ─────────────────────────────────────────────────────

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

        RegisterHangfireRecurringJobs(configuration);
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

            // Only SubscriptionReconciliationJob implements IAutoRegisteredJob
            services.AddScoped<IAutoRegisteredJob>(sp =>
                sp.GetRequiredService<SubscriptionReconciliationJob>()
            );
        }
    }

    // ── NATIVE ──

    private static void ConfigureNative(IServiceCollection services)
    {
        // NativeRecurringJobService is a BackgroundService that runs a timer loop
        // and discovers all IAutoRegisteredJob implementations from DI.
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

    private static void RegisterHangfireRecurringJobs(IConfiguration configuration)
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

        // ── Subscription Reconciliation ──
        var subRecon =
            configuration
                .GetSection(SubscriptionReconciliationSettings.SectionName)
                .Get<SubscriptionReconciliationSettings>()
            ?? new SubscriptionReconciliationSettings();

        if (subRecon.Enabled)
        {
            var entitlementsLoaded =
                string.IsNullOrEmpty(moduleName)
                || moduleName.Equals("Entitlements", StringComparison.OrdinalIgnoreCase);
            if (entitlementsLoaded)
            {
                RecurringJob.AddOrUpdate<SubscriptionReconciliationJob>(
                    "entitlements-subscription-reconciliation",
                    job => job.ExecuteAsync(CancellationToken.None),
                    subRecon.CronExpression,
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
                        cleanupOptions.CronExpression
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
                        cleanupOptions.CronExpression
                    );
                }
            }

            // Subscription Reconciliation
            var subRecon =
                configuration
                    .GetSection(SubscriptionReconciliationSettings.SectionName)
                    .Get<SubscriptionReconciliationSettings>()
                ?? new SubscriptionReconciliationSettings();

            if (subRecon.Enabled)
            {
                var entitlementsLoaded =
                    string.IsNullOrEmpty(moduleName)
                    || moduleName.Equals("Entitlements", StringComparison.OrdinalIgnoreCase);
                if (entitlementsLoaded)
                {
                    RegisterQuartzJob<SubscriptionReconciliationJob>(
                        q,
                        "entitlements-subscription-reconciliation",
                        subRecon.CronExpression
                    );
                }
            }
        });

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
        string cronExpression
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
                .WithCronSchedule(cronExpression)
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
