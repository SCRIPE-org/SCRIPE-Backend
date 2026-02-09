namespace API.Extensions;

/// <summary>
/// CORS configuration settings from appsettings.json
/// </summary>
public class CorsSettings
{
    public const string SectionName = "Cors";

    /// <summary>
    /// Allowed origins for Production policy.
    /// Leave empty or null to allow all origins (not recommended for production).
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
                            "http://192.168.1.10:3000"
                        )
                        .AllowAnyMethod()
                        .AllowAnyHeader()
                        .AllowCredentials()
                        .WithExposedHeaders("X-SignalR-User-Agent")
            );

            // Production policy: Restricted origins from configuration
            // To use: Set "Cors:AllowedOrigins" in appsettings.json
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
                            .AllowAnyHeader();

                        if (corsSettings.AllowCredentials)
                        {
                            builder.AllowCredentials();
                        }
                    }
                    else
                    {
                        // Fallback: Allow all if no origins are configured
                        // WARNING: Not recommended for production!
                        builder.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader();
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
    /// </summary>
    public static IApplicationBuilder UseCorsConfiguration(
        this IApplicationBuilder app,
        IWebHostEnvironment environment
    )
    {
        var policyName = environment.IsDevelopment() ? "Development" : "Production";
        return app.UseCors(policyName);
    }
}
