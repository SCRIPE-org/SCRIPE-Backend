using Core.Infrastructure.BackgroundJobs;
using Entitlements.Infrastructure.BackgroundJobs;
using Hangfire;
using Hangfire.Dashboard;
using Hangfire.MemoryStorage;
using Hangfire.SqlServer;

namespace API.Extensions;

/// <summary>
/// Background jobs settings from appsettings.json
/// </summary>
public class BackgroundJobsSettings
{
    public const string SectionName = "BackgroundJobs";

    /// <summary>
    /// Enable background jobs processing.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Use Hangfire for persistent background jobs.
    /// When false, uses in-memory queue (simpler but not persistent).
    /// </summary>
    public bool UseHangfire { get; set; } = false;

    /// <summary>
    /// Polling interval in seconds for checking new jobs.
    /// </summary>
    public int PollingIntervalSeconds { get; set; } = 30;
}

/// <summary>
/// Subscription reconciliation / expiration job settings.
/// Configurable via "BackgroundJobs:SubscriptionReconciliation" in appsettings.json.
/// </summary>
public class SubscriptionReconciliationSettings
{
    public const string SectionName = "BackgroundJobs:SubscriptionReconciliation";

    /// <summary>Enable/disable the subscription expiration job independently.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>CRON expression for scheduling. Default: 2:00 AM daily.</summary>
    public string CronExpression { get; set; } = "0 2 * * *";
}

/// <summary>
/// Background jobs configuration with Hangfire support.
/// Hangfire persists jobs to database - survives application restarts.
/// </summary>
public static class BackgroundJobsConfiguration
{
    /// <summary>
    /// Add background jobs services.
    /// </summary>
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
        {
            return services;
        }

        if (settings.UseHangfire)
        {
            var connectionString = configuration.GetValue<string>("Database:ConnectionString");
            var provider = configuration.GetValue<string>("Database:Provider") ?? "SqlServer";

            if (string.IsNullOrEmpty(connectionString))
            {
                // Fall back to in-memory if no connection string
                return services;
            }

            // Configure Hangfire Storage
            if (provider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase))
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
            else if (
                provider.StartsWith("Npgsql", StringComparison.OrdinalIgnoreCase)
                || provider.StartsWith("PostgreSql", StringComparison.OrdinalIgnoreCase)
            )
            {
                // To use PostgreSQL, the project needs Hangfire.PostgreSql
                // For now, if not specifically SqlServer, we fallback to MemoryStorage to avoid crash
                services.AddHangfire(config =>
                    config
                        .UseSimpleAssemblyNameTypeSerializer()
                        .UseRecommendedSerializerSettings()
                        .UseMemoryStorage()
                );
            }
            else
            {
                // Fallback for Oracle/Other providers without specific adapter installed
                // Prevents crash by ensuring IBackgroundJobClient is registered
                services.AddHangfire(config =>
                    config
                        .UseSimpleAssemblyNameTypeSerializer()
                        .UseRecommendedSerializerSettings()
                        .UseMemoryStorage()
                );
            }

            // Add Hangfire server to process background jobs
            // Add Hangfire server to process background jobs
            services.AddHangfireServer(options =>
            {
                options.WorkerCount = Environment.ProcessorCount * 2;
                options.Queues = ["default", "emails", "critical"];
            });

            // Register shared SoftDeleteCleanupOptions (used by all module cleanup jobs)
            services.Configure<SoftDeleteCleanupOptions>(
                configuration.GetSection(SoftDeleteCleanupOptions.SectionName)
            );

            // Register Identity cleanup job only when Identity module is loaded
            var moduleName = Environment.GetEnvironmentVariable("MODULE_NAME") ?? "";
            var identityLoaded =
                string.IsNullOrEmpty(moduleName)
                || moduleName.Equals("Identity", StringComparison.OrdinalIgnoreCase);

            if (identityLoaded)
            {
                services.AddScoped<Identity.Infrastructure.BackgroundJobs.IdentitySoftDeleteCleanupJob>();
            }

            // Register Entitlements cleanup job when module is loaded
            {
                var entitlementsLoaded =
                    string.IsNullOrEmpty(moduleName)
                    || moduleName.Equals("Entitlements", StringComparison.OrdinalIgnoreCase);
                if (entitlementsLoaded)
                {
                    services.AddScoped<Entitlements.Infrastructure.BackgroundJobs.EntitlementsSoftDeleteCleanupJob>();
                    services.AddScoped<Entitlements.Infrastructure.BackgroundJobs.SubscriptionReconciliationJob>();
                }
            }
        } // Close if (settings.UseHangfire)

        return services;
    }

    /// <summary>
    /// Register all recurring jobs with Hangfire.
    /// Call this after app is built, typically in Program.cs.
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

        if (!settings.Enabled || !settings.UseHangfire)
        {
            return;
        }

        // ── Soft-Delete Cleanup Jobs ──
        var cleanupOptions =
            configuration
                .GetSection(SoftDeleteCleanupOptions.SectionName)
                .Get<SoftDeleteCleanupOptions>()
            ?? new SoftDeleteCleanupOptions();

        if (cleanupOptions.Enabled)
        {
            // Register Identity cleanup job when Identity module is loaded
            var moduleName = Environment.GetEnvironmentVariable("MODULE_NAME") ?? "";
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

            // Register Entitlements cleanup job
            {
                var entitlementsLoaded =
                    string.IsNullOrEmpty(moduleName)
                    || moduleName.Equals("Entitlements", StringComparison.OrdinalIgnoreCase);
                if (entitlementsLoaded)
                {
                    RecurringJob.AddOrUpdate<Entitlements.Infrastructure.BackgroundJobs.EntitlementsSoftDeleteCleanupJob>(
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
        }

        // ── Subscription Reconciliation / Expiration Job ──
        var subReconSettings =
            configuration
                .GetSection(SubscriptionReconciliationSettings.SectionName)
                .Get<SubscriptionReconciliationSettings>()
            ?? new SubscriptionReconciliationSettings();

        if (subReconSettings.Enabled)
        {
            var moduleName2 = Environment.GetEnvironmentVariable("MODULE_NAME") ?? "";
            var entitlementsLoaded2 =
                string.IsNullOrEmpty(moduleName2)
                || moduleName2.Equals("Entitlements", StringComparison.OrdinalIgnoreCase);

            if (entitlementsLoaded2)
            {
                RecurringJob.AddOrUpdate<Entitlements.Infrastructure.BackgroundJobs.SubscriptionReconciliationJob>(
                    "entitlements-subscription-reconciliation",
                    job => job.ExecuteAsync(CancellationToken.None),
                    subReconSettings.CronExpression,
                    new RecurringJobOptions
                    {
                        TimeZone = TimeZoneInfo.Utc,
                        MisfireHandling = MisfireHandlingMode.Relaxed,
                    }
                );
            }
        }

        // ── Deferred Email Processing ──
        // Always registered when Hangfire is enabled (not tied to cleanup options)
        // Polls every 30 seconds for pending emails whose ScheduledAt has passed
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

    /// <summary>
    /// Use background jobs middleware (Hangfire dashboard).
    /// </summary>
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

        if (!settings.Enabled || !settings.UseHangfire)
        {
            return app;
        }

        // Hangfire Dashboard - accessible at /hangfire
        app.UseHangfireDashboard(
            "/hangfire",
            new DashboardOptions
            {
                Authorization = [new HangfireDashboardAuthorizationFilter()],
                DashboardTitle = "Background Jobs",
                DisplayStorageConnectionString = false, // Security: hide connection string
            }
        );

        return app;
    }
}

/// <summary>
/// Hangfire Dashboard Authorization Filter.
/// Only allows authenticated admins to access the dashboard.
/// </summary>
public class HangfireDashboardAuthorizationFilter : IDashboardAuthorizationFilter
{
    public bool Authorize(DashboardContext context)
    {
        var httpContext = context.GetHttpContext();

        // In development, allow all access for easier debugging
        if (httpContext.RequestServices.GetService<IWebHostEnvironment>()?.IsDevelopment() == true)
        {
            return true;
        }

        // In production, require authenticated admin
        return httpContext.User.Identity?.IsAuthenticated == true
            && httpContext.User.IsInRole("SuperAdmin");
    }
}
