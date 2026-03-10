namespace API.Extensions;

/// <summary>
/// CORS configuration settings from appsettings.json
/// </summary>
public class CorsSettings
{
    public const string SectionName = "Cors";

    /// <summary>
    /// Allowed origins for Production policy.
    /// Must be configured for non-development environments.
    /// Example: ["https://myapp.com", "https://admin.myapp.com"]
    /// </summary>
    public string[]? AllowedOrigins { get; set; }

    /// <summary>
    /// Whether to allow credentials (cookies, authorization headers).
    /// Only works when AllowedOrigins is specified (not with AllowAll).
    /// </summary>
    public bool AllowCredentials { get; set; } = false;
}

/// <summary>
/// CORS configuration extension methods.
/// Separates CORS logic from Program.cs for cleaner architecture.
/// </summary>
public static class CorsConfiguration
{
    /// <summary>
    /// Add CORS policies to the service collection.
    /// Reads configuration from appsettings.json "Cors" section.
    /// </summary>
    public static IServiceCollection AddCorsConfiguration(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        var corsSettings =
            configuration.GetSection(CorsSettings.SectionName).Get<CorsSettings>()
            ?? new CorsSettings();

        services.AddCors(options =>
        {
            // Development policy: Allow local development origins with credentials
            options.AddPolicy(
                "Development",
                builder =>
                    builder
                        .WithOrigins(
                            "http://localhost:3000",
                            "https://localhost:3000",
                            "http://localhost:3001",
                            "https://localhost:3001",
                            "http://127.0.0.1:8080",
                            "http://192.168.1.10:3000",
                            "http://192.168.137.205:3000"
                        )
                        .AllowAnyMethod()
                        .AllowAnyHeader()
                        .AllowCredentials()
                        .WithExposedHeaders("X-SignalR-User-Agent")
                        // P1.10: Cache preflight for 1 hour — halves latency for cross-origin requests
                        .SetPreflightMaxAge(TimeSpan.FromHours(1))
            );

            // Production policy: Restricted origins from configuration
            options.AddPolicy(
                "Production",
                builder =>
                {
                    if (corsSettings.AllowedOrigins?.Length > 0)
                    {
                        // Restricted: Only allow specified origins
                        builder
                            .WithOrigins(corsSettings.AllowedOrigins)
                            .AllowAnyMethod()
                            .AllowAnyHeader()
                            // P1.10: Cache preflight for 1 hour
                            .SetPreflightMaxAge(TimeSpan.FromHours(1));

                        if (corsSettings.AllowCredentials)
                        {
                            builder.AllowCredentials();
                        }
                    }
                    else
                    {
                        // S0.14: Restrictive default — block all origins
                        // The actual fail-closed validation happens in UseCorsConfiguration
                        builder.SetIsOriginAllowed(_ => false).AllowAnyMethod().AllowAnyHeader();
                    }
                }
            );

            // AllowAll policy: Explicit allow-all for backward compatibility
            options.AddPolicy(
                "AllowAll",
                builder => builder.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader()
            );
        });

        return services;
    }

    /// <summary>
    /// Use the appropriate CORS policy based on environment.
    /// Development uses "Development" policy, Production uses "Production" policy.
    /// S0.14: Fails closed — throws at startup if Production is selected without configured origins.
    /// </summary>
    public static IApplicationBuilder UseCorsConfiguration(
        this IApplicationBuilder app,
        IWebHostEnvironment environment
    )
    {
        if (!environment.IsDevelopment())
        {
            // S0.14: Fail closed — crash early if CORS origins not configured for production
            var config = app.ApplicationServices.GetRequiredService<IConfiguration>();
            var corsSettings = config.GetSection(CorsSettings.SectionName).Get<CorsSettings>();
            if (corsSettings?.AllowedOrigins is null || corsSettings.AllowedOrigins.Length == 0)
            {
                throw new InvalidOperationException(
                    "CORS AllowedOrigins must be configured for non-development environments. "
                        + "Set \"Cors:AllowedOrigins\" in appsettings.json or appsettings.Production.json."
                );
            }
        }

        var policyName = environment.IsDevelopment() ? "Development" : "Production";
        return app.UseCors(policyName);
    }
}
