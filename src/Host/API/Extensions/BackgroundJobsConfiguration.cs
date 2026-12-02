// FILE-EXCEPTION: file length
using System.Reflection;
using Academy.Infrastructure.BackgroundJobs;
using Core.Infrastructure.BackgroundJobs;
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
        var settings =
            configuration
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
        var settings =
            configuration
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
        var settings =
            configuration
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

    private static void ConfigureHangfire(IServiceCollection services, IConfiguration configuration)
    {
        GlobalJobFilters.Filters.Add(
            new AutomaticRetryAttribute { Attempts = 3, DelaysInSeconds = [60, 300, 900] }
        );

        var connectionString = configuration.GetValue<string>("Database:ConnectionString");
        var dbProvider = configuration.GetValue<string>("Database:Provider") ?? "SqlServer";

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
        else if (
            dbProvider.Equals("PostgreSql", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrEmpty(connectionString)
        )
        {
            services.AddHangfire(config =>
                config
                    .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
                    .UseSimpleAssemblyNameTypeSerializer()
                    .UseRecommendedSerializerSettings()
                    .UsePostgreSqlStorage(c => c.UseNpgsqlConnection(connectionString))
            );
        }
        else if (
            dbProvider.Equals("Oracle", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrEmpty(connectionString)
        )
        {
            services.AddHangfire(config =>
                config
                    .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
                    .UseSimpleAssemblyNameTypeSerializer()
                    .UseRecommendedSerializerSettings()
                    .UseStorage(new OracleStorage(connectionString))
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
