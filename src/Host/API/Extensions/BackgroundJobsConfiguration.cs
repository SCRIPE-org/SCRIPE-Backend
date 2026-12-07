// FILE-EXCEPTION: file length
using System.Reflection;
using Academy.Infrastructure.BackgroundJobs;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.Database;
using CRM.Infrastructure.BackgroundJobs;
using DataTransfer.Infrastructure.BackgroundJobs;
using Finance.Infrastructure.BackgroundJobs;
using Hangfire;
using Hangfire.MemoryStorage;
using Hangfire.Oracle.Core;
using Hangfire.PostgreSql;
using Hangfire.SqlServer;
using Quartz;

namespace API.Extensions;

/// <summary>
/// Multi-provider background jobs configuration.
/// Jobs are discovered from DI through IAutoRegisteredJob.
/// </summary>
public static class BackgroundJobsConfiguration
{
    public static IServiceCollection AddBackgroundJobsConfiguration(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        var settings = configuration
            .GetSection(BackgroundJobsSettings.SectionName)
            .Get<BackgroundJobsSettings>()
            ?? new BackgroundJobsSettings();

        services.AddSingleton(settings);
        services.Configure<SoftDeleteCleanupOptions>(
            configuration.GetSection(SoftDeleteCleanupOptions.SectionName)
        );

        if (!settings.Enabled)
            return services;

        switch (settings.ResolvedProvider.ToLowerInvariant())
        {
            case "hangfire":
                ConfigureHangfire(services, configuration);
                break;

            case "quartz":
                ConfigureQuartz(services);
                break;

            case "native":
            default:
                ConfigureNative(services);
                break;
        }

        return services;
    }

    public static IApplicationBuilder UseBackgroundJobsConfiguration(
        this IApplicationBuilder app,
        IConfiguration configuration
    )
    {
        var settings = configuration
            .GetSection(BackgroundJobsSettings.SectionName)
            .Get<BackgroundJobsSettings>()
            ?? new BackgroundJobsSettings();

        if (!settings.Enabled)
            return app;

        if (settings.ResolvedProvider.Equals("Hangfire", StringComparison.OrdinalIgnoreCase))
        {
            app.UseHangfireDashboard(
                "/hangfire",
                new DashboardOptions
                {
                    Authorization = [new HangfireDashboardAuthorizationFilter()],
                    IsReadOnlyFunc = HangfireDashboardAuthorizationFilter.IsReadOnly,
                    DashboardTitle =
                        $"{configuration["Branding:PlatformName"] ?? "SCRIPE"} Background Jobs",
                    DisplayStorageConnectionString = false,
                }
            );
        }

        return app;
    }

    public static void RegisterRecurringJobs(
        this IApplicationBuilder app,
        IConfiguration configuration
    )
    {
        var settings = configuration
            .GetSection(BackgroundJobsSettings.SectionName)
            .Get<BackgroundJobsSettings>()
            ?? new BackgroundJobsSettings();

        if (!settings.Enabled)
            return;

        if (settings.ResolvedProvider.Equals("Hangfire", StringComparison.OrdinalIgnoreCase))
        {
            RegisterHangfireRecurringJobs(app.ApplicationServices, settings);
        }
        else if (settings.ResolvedProvider.Equals("Quartz", StringComparison.OrdinalIgnoreCase))
        {
            RegisterQuartzRecurringJobs(app.ApplicationServices, settings);
        }
    }

    private static void ConfigureNative(IServiceCollection services)
    {
        services.AddHostedService<NativeRecurringJobService>();
    }

    /// <summary>
    /// Ensures Hangfire database tables exist using the privileged
    /// <c>Database:MigrationConnectionString</c> when Hangfire persistent storage is enabled and
    /// a dedicated migrator connection is configured (so least-privilege runtime roles like
    /// <c>scripe_app</c> never execute Hangfire DDL on startup).
    /// </summary>
    public static void EnsureHangfireSchemaIfConfigured(
        IConfiguration configuration,
        ILogger logger
    )
    {
        var settings = configuration
            .GetSection(BackgroundJobsSettings.SectionName)
            .Get<BackgroundJobsSettings>()
            ?? new BackgroundJobsSettings();

        if (
            !settings.Enabled
            || !settings.ResolvedProvider.Equals("Hangfire", StringComparison.OrdinalIgnoreCase)
            || configuration.GetValue("BackgroundJobs:Hangfire:UseInMemoryStorage", false)
        )
        {
            return;
        }

        var dbOptions = BindDatabaseOptions(configuration);
        var runtimeConnStr = dbOptions.GetConnectionString("Core");
        var migrationConnStr = dbOptions.GetMigrationConnectionString("Core");
        if (
            string.IsNullOrWhiteSpace(migrationConnStr)
            || string.Equals(migrationConnStr, runtimeConnStr, StringComparison.Ordinal)
        )
        {
            return;
        }

        var dbProvider = dbOptions.GetModuleProvider("Core");
        try
        {
            switch (dbProvider)
            {
                case DatabaseProvider.PostgreSql:
                    _ = new PostgreSqlStorage(
                        migrationConnStr,
                        new PostgreSqlStorageOptions { PrepareSchemaIfNecessary = true }
                    );
                    break;

                case DatabaseProvider.SqlServer:
                    _ = new SqlServerStorage(
                        migrationConnStr,
                        new SqlServerStorageOptions
                        {
                            SchemaName = "HangFire",
                            PrepareSchemaIfNecessary = true,
                        }
                    );
                    break;

                case DatabaseProvider.Oracle:
                    using (
                        var _ = new OracleStorage(
                            migrationConnStr,
                            new OracleStorageOptions { PrepareSchemaIfNecessary = true }
                        )
                    )
                    {
                        // Constructor executes OracleObjectsInstaller when PrepareSchemaIfNecessary = true.
                    }
                    break;
            }

            logger.LogInformation(
                "Ensured Hangfire storage schema ({Provider}) using Database:MigrationConnectionString.",
                dbProvider
            );
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "Could not pre-initialize Hangfire storage schema ({Provider}) using Database:MigrationConnectionString.",
                dbProvider
            );
        }
    }

    private static void ConfigureHangfire(IServiceCollection services, IConfiguration configuration)
    {
        GlobalJobFilters.Filters.Add(
            new AutomaticRetryAttribute { Attempts = 3, DelaysInSeconds = [60, 300, 900] }
        );
        GlobalJobFilters.Filters.Add(new HangfireRlsElevationServerFilter());

        var dbOptions = BindDatabaseOptions(configuration);
        var connectionString = dbOptions.GetConnectionString("Core");
        var migrationConnectionString = dbOptions.GetMigrationConnectionString("Core");
        var hasDedicatedMigrationConnection =
            !string.IsNullOrWhiteSpace(migrationConnectionString)
            && !string.Equals(
                migrationConnectionString,
                connectionString,
                StringComparison.Ordinal
            );
        var dbProvider = dbOptions.GetModuleProvider("Core");

        // Never let a least-privilege runtime role (or a host configured with a separate
        // Database:MigrationConnectionString) execute Hangfire schema DDL at runtime.
        var runtimePrepareSchema =
            !hasDedicatedMigrationConnection
            && !(
                dbOptions.RowLevelSecurity.Enabled
                && dbOptions.RowLevelSecurity.EnforcementMode == RlsEnforcementMode.Enforce
                && (
                    !dbOptions.RowLevelSecurity.AllowUnrestrictedRuntimeRoleInDevelopment
                    || IsLeastPrivilegeRoleConnection(connectionString)
                )
            );

        if (configuration.GetValue("BackgroundJobs:Hangfire:UseInMemoryStorage", false))
        {
            services.AddHangfire(config =>
                config
                    .UseSimpleAssemblyNameTypeSerializer()
                    .UseRecommendedSerializerSettings()
                    .UseMemoryStorage()
            );
        }
        else if (
            dbProvider == DatabaseProvider.SqlServer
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
                            PrepareSchemaIfNecessary = runtimePrepareSchema,
                        }
                    )
            );
        }
        else if (
            dbProvider == DatabaseProvider.PostgreSql
            && !string.IsNullOrEmpty(connectionString)
        )
        {
            services.AddHangfire(config =>
                config
                    .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
                    .UseSimpleAssemblyNameTypeSerializer()
                    .UseRecommendedSerializerSettings()
                    .UsePostgreSqlStorage(
                        c => c.UseNpgsqlConnection(connectionString),
                        new PostgreSqlStorageOptions
                        {
                            PrepareSchemaIfNecessary = runtimePrepareSchema,
                        }
                    )
            );
        }
        else if (dbProvider == DatabaseProvider.Oracle && !string.IsNullOrEmpty(connectionString))
        {
            services.AddHangfire(config =>
                config
                    .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
                    .UseSimpleAssemblyNameTypeSerializer()
                    .UseRecommendedSerializerSettings()
                    .UseStorage(
                        new OracleStorage(
                            connectionString,
                            new OracleStorageOptions
                            {
                                PrepareSchemaIfNecessary = runtimePrepareSchema,
                            }
                        )
                    )
            );
        }
        else
        {
            throw new InvalidOperationException(
                $"Hangfire provider cannot initialize persistent storage for provider '{dbProvider}'. "
                    + "Ensure Database:ConnectionString is set for your chosen database provider (SqlServer, PostgreSql, or Oracle), "
                    + "use BackgroundJobs:Provider = Quartz or Native, "
                    + "or set BackgroundJobs:Hangfire:UseInMemoryStorage = true for local in-memory development."
            );
        }

        services.AddHangfireServer(options =>
        {
            options.WorkerCount = Environment.ProcessorCount * 2;
            options.Queues = ["critical", "emails", "default"];
        });
    }

    private static DatabaseOptions BindDatabaseOptions(IConfiguration configuration)
    {
        var dbOptions = new DatabaseOptions();
        configuration.GetSection(DatabaseOptions.SectionName).Bind(dbOptions);
        if (string.IsNullOrEmpty(dbOptions.ConnectionString))
        {
            dbOptions.ConnectionString = configuration.GetConnectionString("DefaultConnection")
                ?? "";
        }

        return dbOptions;
    }

    private static bool IsLeastPrivilegeRoleConnection(string? connectionString) =>
        !string.IsNullOrWhiteSpace(connectionString)
        && connectionString.Contains("scripe_app", StringComparison.OrdinalIgnoreCase);

    private static void ConfigureQuartz(IServiceCollection services)
    {
        services.AddQuartz();

        services.AddQuartzHostedService(options =>
        {
            options.WaitForJobsToComplete = true;
        });
    }

    private static List<JobRegistration> DiscoverJobs(
        IServiceProvider serviceProvider,
        BackgroundJobsSettings settings
    )
    {
        var rawModuleName = Environment.GetEnvironmentVariable("MODULE_NAME") ?? "";

        // Gateway runs absolutely NO business or core background jobs
        if (string.Equals(rawModuleName, "Gateway", StringComparison.OrdinalIgnoreCase))
        {
            return new List<JobRegistration>();
        }

        var configuration = serviceProvider.GetRequiredService<IConfiguration>();
        var dynamicModule = new DynamicModuleName(rawModuleName, configuration);
        var isMonolith = string.IsNullOrEmpty(rawModuleName);

        using var scope = serviceProvider.CreateScope();

        return scope
            .ServiceProvider.GetServices<IAutoRegisteredJob>()
            .GroupBy(job => job.JobId, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .Where(job =>
            {
                var jobType = job.GetType();
                var ownership = jobType.GetCustomAttribute<JobOwnershipAttribute>();

                if (ownership == null)
                {
                    // Jobs without ownership attribute (like Outbox processing) run everywhere except Gateway
                    return true;
                }

                if (isMonolith)
                {
                    // Monolith runs all jobs
                    return true;
                }

                // Run only if the active server role loads any of the allowed modules for this job
                return ownership.AllowedModules.Any(m =>
                    dynamicModule.Equals(m, StringComparison.OrdinalIgnoreCase)
                );
            })
            .Select(job =>
            {
                var (enabled, cron) = ResolveJobSettings(settings, job);
                return new JobRegistration(job.JobId, job.GetType(), enabled, cron);
            })
            .ToList();
    }

    private static void RegisterHangfireRecurringJobs(
        IServiceProvider serviceProvider,
        BackgroundJobsSettings settings
    )
    {
        foreach (var job in DiscoverJobs(serviceProvider, settings))
        {
            if (!job.Enabled)
                continue;

            RegisterSingleHangfireJob(job.JobType, job.JobId, job.CronExpression);
        }
    }

    private static void RegisterSingleHangfireJob(Type jobType, string jobId, string cronExpression)
    {
        var method = typeof(BackgroundJobsConfiguration)
            .GetMethod(
                nameof(RegisterSingleHangfireJobGeneric),
                BindingFlags.NonPublic | BindingFlags.Static
            )!
            .MakeGenericMethod(jobType);

        method.Invoke(null, [jobId, cronExpression]);
    }

    private static void RegisterSingleHangfireJobGeneric<TJob>(string jobId, string cronExpression)
        where TJob : class, IAutoRegisteredJob
    {
        RecurringJob.AddOrUpdate<TJob>(
            jobId,
            job => job.ExecuteAsync(CancellationToken.None),
            cronExpression,
            new RecurringJobOptions
            {
                TimeZone = TimeZoneInfo.Utc,
                MisfireHandling = MisfireHandlingMode.Relaxed,
            }
        );
    }

    private static void RegisterQuartzRecurringJobs(
        IServiceProvider serviceProvider,
        BackgroundJobsSettings settings
    )
    {
        var schedulerFactory = serviceProvider.GetRequiredService<ISchedulerFactory>();
        var scheduler = schedulerFactory.GetScheduler().GetAwaiter().GetResult();

        foreach (var job in DiscoverJobs(serviceProvider, settings))
        {
            if (!job.Enabled)
                continue;

            var jobKey = new JobKey(job.JobId, "recurring-jobs");
            var triggerKey = new TriggerKey($"{job.JobId}-trigger", "recurring-triggers");

            var jobDetail = JobBuilder
                .Create<QuartzRecurringJobAdapter>()
                .WithIdentity(jobKey)
                .UsingJobData(
                    QuartzRecurringJobAdapter.JobTypeKey,
                    job.JobType.AssemblyQualifiedName!
                )
                .Build();

            var trigger = TriggerBuilder
                .Create()
                .WithIdentity(triggerKey)
                .ForJob(jobKey)
                .WithCronSchedule(ToQuartzCron(job.CronExpression))
                .WithDescription($"CRON trigger for {job.JobId}")
                .Build();

            scheduler.DeleteJob(jobKey).GetAwaiter().GetResult();
            scheduler.ScheduleJob(jobDetail, trigger).GetAwaiter().GetResult();
        }
    }

    private static (bool Enabled, string CronExpression) ResolveJobSettings(
        BackgroundJobsSettings settings,
        IAutoRegisteredJob job
    )
    {
        if (settings.Jobs.TryGetValue(job.JobId, out var jobOverride))
        {
            return (
                jobOverride.Enabled ?? job.Enabled,
                jobOverride.CronExpression ?? job.CronExpression
            );
        }

        return (job.Enabled, job.CronExpression);
    }

    private static string ToQuartzCron(string standardCron)
    {
        var parts = standardCron.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 5)
            return standardCron;

        var dayOfMonth = parts[2];
        var dayOfWeek = parts[4];

        if (dayOfWeek != "*")
            dayOfMonth = "?";
        else
            dayOfWeek = "?";

        return $"0 {parts[0]} {parts[1]} {dayOfMonth} {parts[3]} {dayOfWeek}";
    }

    private sealed record JobRegistration(
        string JobId,
        Type JobType,
        bool Enabled,
        string CronExpression
    );
}
