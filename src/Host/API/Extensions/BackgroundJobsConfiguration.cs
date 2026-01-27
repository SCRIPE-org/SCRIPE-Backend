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
    /// Polling interval in seconds for checking new jobs.
    /// Only used when Hangfire is not available (e.g., Oracle without Hangfire.Pro).
    /// </summary>
    public int PollingIntervalSeconds { get; set; } = 30;
}

/// <summary>
/// Background jobs configuration.
///
/// IMPORTANT: Hangfire storage providers:
/// - SQL Server: Install Hangfire.SqlServer (free)
/// - PostgreSQL: Install Hangfire.PostgreSql (free)
/// - Oracle: Requires Hangfire.Pro (paid) - use simple hosted service instead
///
/// This template provides a Hangfire-ready configuration.
/// For production Oracle environments, consider using Quartz.NET or a custom solution.
/// </summary>
public static class BackgroundJobsConfiguration
{
    /// <summary>
    /// Add background jobs services.
    /// NOTE: You must install the appropriate Hangfire storage package for your database:
    /// - dotnet add package Hangfire.SqlServer (for SQL Server)
    /// - dotnet add package Hangfire.PostgreSql (for PostgreSQL)
    ///
    /// Then uncomment the Hangfire configuration below.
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

        if (!settings.Enabled)
        {
            return services;
        }

        var provider = configuration.GetValue<string>("Database:Provider") ?? "SqlServer";
        var connectionString = configuration.GetValue<string>("Database:ConnectionString");

        // HANGFIRE CONFIGURATION (Uncomment after installing the appropriate package)
        /*
        // For SQL Server:
        // services.AddHangfire(config => config
        //     .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
        //     .UseSimpleAssemblyNameTypeSerializer()
        //     .UseRecommendedSerializerSettings()
        //     .UseSqlServerStorage(connectionString));
        // services.AddHangfireServer();
        
        // For PostgreSQL:
        // services.AddHangfire(config => config
        //     .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
        //     .UseSimpleAssemblyNameTypeSerializer()
        //     .UseRecommendedSerializerSettings()
        //     .UsePostgreSqlStorage(options => options.UseNpgsqlConnection(connectionString)));
        // services.AddHangfireServer();
        */

        // For Oracle or simpler needs: Use hosted service pattern
        // This is a placeholder - implement IBackgroundJobService in your module
        services.AddSingleton(settings);

        return services;
    }

    /// <summary>
    /// Use background jobs middleware (Hangfire dashboard).
    /// NOTE: Uncomment after installing Hangfire.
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

        if (!settings.Enabled)
        {
            return app;
        }

        // HANGFIRE DASHBOARD (Uncomment after installing Hangfire)
        /*
        app.UseHangfireDashboard("/hangfire", new DashboardOptions
        {
            Authorization = new[] { new HangfireDashboardAuthorizationFilter() }
        });
        */

        return app;
    }
}

/*
// Sample Hangfire Dashboard Authorization Filter
// Uncomment and customize as needed:
//
// public class HangfireDashboardAuthorizationFilter : IDashboardAuthorizationFilter
// {
//     public bool Authorize(DashboardContext context)
//     {
//         var httpContext = context.GetHttpContext();
//         // Only allow authenticated admins
//         return httpContext.User.Identity?.IsAuthenticated == true
//             && httpContext.User.IsInRole("Admin");
//     }
// }
*/
