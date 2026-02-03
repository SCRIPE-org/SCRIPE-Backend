using Hangfire;
using Microsoft.Extensions.DependencyInjection;

namespace Core.Infrastructure.BackgroundJobs;

/// <summary>
/// Extension methods for registering Hangfire and background jobs.
/// </summary>
public static class HangfireExtensions
{
    /// <summary>
    /// Add Hangfire services with SQL Server storage.
    /// </summary>
    public static IServiceCollection AddHangfireServices(
        this IServiceCollection services,
        string connectionString,
        Action<IGlobalConfiguration>? configure = null)
    {
        services.AddHangfire(configuration =>
        {
            configuration
                .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
                .UseSimpleAssemblyNameTypeSerializer()
                .UseRecommendedSerializerSettings()
                .UseSqlServerStorage(connectionString, new Hangfire.SqlServer.SqlServerStorageOptions
                {
                    CommandBatchMaxTimeout = TimeSpan.FromMinutes(5),
                    SlidingInvisibilityTimeout = TimeSpan.FromMinutes(5),
                    QueuePollInterval = TimeSpan.Zero,
                    UseRecommendedIsolationLevel = true,
                    DisableGlobalLocks = true,
                    SchemaName = "HangFire" // Separate schema for clarity
                });

            configure?.Invoke(configuration);
        });

        services.AddHangfireServer(options =>
        {
            options.WorkerCount = Environment.ProcessorCount; // Scale with CPU
            options.Queues = ["default", "critical", "low"];
        });

        return services;
    }

    /// <summary>
    /// Register a recurring job with Hangfire.
    /// </summary>
    public static void RegisterRecurringJob<TJob>(
        this IRecurringJobManager manager,
        string jobId,
        string cronExpression,
        string queue = "default")
        where TJob : IRecurringJob
    {
        manager.AddOrUpdate<TJob>(
            jobId,
            job => job.ExecuteAsync(CancellationToken.None),
            cronExpression,
            new RecurringJobOptions
            {
                TimeZone = TimeZoneInfo.Local,
                MisfireHandling = MisfireHandlingMode.Relaxed
            });
    }
}
