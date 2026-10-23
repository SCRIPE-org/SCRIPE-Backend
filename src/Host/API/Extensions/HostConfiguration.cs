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
        var envName = builder.Environment.EnvironmentName;
        var isLocalOrDev = !envName.Equals("Production", StringComparison.OrdinalIgnoreCase) &&
                           !envName.Equals("Staging", StringComparison.OrdinalIgnoreCase);

        if (isLocalOrDev)
        {
            builder.Configuration.AddJsonFile("appsettings.local.json", optional: true, reloadOnChange: true);
        }
        builder.Configuration.AddJsonFile("appsettings.Secrets.json", optional: true, reloadOnChange: true);

        // Load .env files so they override the appsettings configurations
        if (isLocalOrDev)
        {
            var devEnvFile = $".env.{envName.ToLowerInvariant()}";
            var hasDevEnv = HasDotEnvFile(devEnvFile);
            var hasLocalEnv = HasDotEnvFile(".env.local");

            if (hasDevEnv || hasLocalEnv)
            {
                if (hasDevEnv)
                {
                    builder.Configuration.LoadDotEnvFile(devEnvFile);
                }
                if (hasLocalEnv)
                {
                    builder.Configuration.LoadDotEnvFile(".env.local");
                }
            }
            else
            {
                // Fallback to default .env if neither dev nor local file exists
                builder.Configuration.LoadDotEnvFile(".env");
            }
        }
        else
        {
            builder.Configuration.LoadDotEnvFile(".env");
            builder.Configuration.LoadDotEnvFile($".env.{envName.ToLowerInvariant()}");
        }

        builder.Configuration.AddEnvironmentVariables();
        builder.Configuration.AddEnvironmentVariables(brandingEnvPrefix);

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

    private static string? ResolveDotEnvFilePath(string fileName)
    {
        var candidates = new List<string>
        {
            System.IO.Path.Combine(System.AppContext.BaseDirectory, fileName),
            System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), fileName),
        };

        try
        {
            var dir = new System.IO.DirectoryInfo(System.IO.Directory.GetCurrentDirectory());
            for (int i = 0; i < 3 && dir?.Parent != null; i++)
            {
                candidates.Add(System.IO.Path.Combine(dir.Parent.FullName, fileName));
                dir = dir.Parent;
            }
        }
        catch
        {
            // Ignore path traversal errors
        }

        return candidates.FirstOrDefault(System.IO.File.Exists);
    }

    private static bool HasDotEnvFile(string fileName) => ResolveDotEnvFilePath(fileName) != null;

    private static void LoadDotEnvFile(this IConfigurationBuilder configBuilder, string fileName)
    {
        var filePath = ResolveDotEnvFilePath(fileName);
        if (filePath == null) return;

        try
        {
            var lines = System.IO.File.ReadAllLines(filePath);
            var dict = new System.Collections.Generic.Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            foreach (var line in lines)
            {
                var trimmed = line.Trim();
                if (string.IsNullOrWhiteSpace(trimmed) || trimmed.StartsWith("#")) continue;

                var parts = trimmed.Split('=', 2);
                if (parts.Length != 2) continue;

                var key = parts[0].Trim();
                var val = parts[1].Trim();

                if (val.Length >= 2)
                {
                    if ((val.StartsWith("\"") && val.EndsWith("\"")) || (val.StartsWith("'") && val.EndsWith("'")))
                    {
                        val = val[1..^1];
                    }
                }

                var configKey = key.Replace("__", ":");
                dict[configKey] = val;

                if (key.Equals("CACHE_MODE", StringComparison.OrdinalIgnoreCase))
                {
                    dict["Cache:Mode"] = val;
                }
                else if (key.Equals("REDIS_CONNECTION_STRING", StringComparison.OrdinalIgnoreCase) ||
                         key.Equals("CACHE_REDIS_CONNECTION_STRING", StringComparison.OrdinalIgnoreCase))
                {
                    dict["Cache:RedisConnectionString"] = val;
                }
            }

            configBuilder.AddInMemoryCollection(dict);
        }
        catch
        {
            // Fail silently
        }
    }
}
