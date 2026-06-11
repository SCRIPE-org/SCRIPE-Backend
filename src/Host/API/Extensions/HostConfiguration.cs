
using Microsoft.AspNetCore.Server.Kestrel.Core;

namespace API.Extensions;

/// <summary>
/// Host-level configuration: Kestrel limits, secrets provider chain,
/// branding diagnostics, and production secret validation.
/// </summary>
public static class HostConfiguration
{
    /// <summary>
    /// Configures Kestrel server limits, secrets provider chain, and startup validation.
    /// </summary>
    public static void ConfigureHostDefaults(this WebApplicationBuilder builder)
    {
        // P2.6: Kestrel server limits — defense against oversized uploads and connection exhaustion
        builder.WebHost.ConfigureKestrel(options =>
        {
            options.Limits.MaxRequestBodySize = 55 * 1024 * 1024; // 55 MB (supports 50MB video upload)
            options.Limits.MaxConcurrentConnections = 1000;
            options.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(30);
        });

        // S0.8: Secrets provider chain — override priority: UserSecrets > EnvVars > Secrets.json > appsettings.json
        var brandingEnvPrefix = builder.Configuration["Branding:EnvironmentPrefix"] ?? "SCRIPE_";
        builder
            .Configuration.AddJsonFile("appsettings.Secrets.json", optional: true, reloadOnChange: true)
            .AddEnvironmentVariables(brandingEnvPrefix);
        if (builder.Environment.IsDevelopment())
        {
            builder.Configuration.AddUserSecrets<Program>(optional: true);
        }

        // S0.16: Validate production secrets — crashes at startup if placeholder secrets detected
        builder.ValidateProductionSecrets();

        // Initialize platform diagnostics with branding (must be before AddScripeObservability)
        var brandingServiceName = builder.Configuration["Branding:ServiceName"] ?? "SCRIPE";
        var brandingMetricsPrefix = builder.Configuration["Branding:MetricsPrefix"] ?? "scripe";
        Core.Infrastructure.Observability.ScripeDiagnostics.Initialize(brandingServiceName, brandingMetricsPrefix);
    }
}
