using Microsoft.AspNetCore.Server.Kestrel.Core;

namespace API.Extensions;

/// <summary>
/// Host-level configuration: Kestrel limits, secrets provider chain,
/// branding diagnostics, and production secret validation.
/// </summary>
public static partial class HostConfiguration
{
    /// <summary>
    /// Configures Kestrel server limits, secrets provider chain, and startup validation.
    /// </summary>
    public static void ConfigureHostDefaults(this WebApplicationBuilder builder)
    {
        // P2.6: Kestrel server limits & banner suppression — defense against oversized uploads,
        // connection exhaustion, and Server: Kestrel version disclosure.
        builder.WebHost.ConfigureKestrel(ConfigureKestrelOptions);
        builder.Services.AddSecurityConfiguration();

        // S0.8: Secrets provider chain — override priority: UserSecrets > EnvVars > Secrets.json > appsettings.local.json > .env > appsettings.json
        var brandingEnvPrefix = builder.Configuration["Branding:EnvironmentPrefix"] ?? "SCRIPE_";
        var envName = builder.Environment.EnvironmentName;
        var isLocalOrDev =
            !envName.Equals("Production", StringComparison.OrdinalIgnoreCase)
            && !envName.Equals("Staging", StringComparison.OrdinalIgnoreCase);

        // Load base .env files first
        if (isLocalOrDev)
        {
            var devEnvFile = $".env.{envName.ToLowerInvariant()}";
            if (HasDotEnvFile(devEnvFile))
            {
                builder.Configuration.LoadDotEnvFile(devEnvFile);
            }
            else
            {
                builder.Configuration.LoadDotEnvFile(".env");
            }
        }
        else
        {
            builder.Configuration.LoadDotEnvFile(".env");
            builder.Configuration.LoadDotEnvFile($".env.{envName.ToLowerInvariant()}");
        }

        // Local configuration overrides take precedence over base .env
        if (isLocalOrDev)
        {
            builder.Configuration.AddJsonFile(
                "appsettings.local.json",
                optional: true,
                reloadOnChange: true
            );
            if (HasDotEnvFile(".env.local"))
            {
                builder.Configuration.LoadDotEnvFile(".env.local");
            }
        }
        builder.Configuration.AddJsonFile(
            "appsettings.Secrets.json",
            optional: true,
            reloadOnChange: true
        );

        builder.Configuration.AddEnvironmentVariables();
        builder.Configuration.AddEnvironmentVariables(brandingEnvPrefix);

        if (builder.Environment.IsDevelopment())
        {
            builder.Configuration.AddUserSecrets<Program>(optional: true);
        }

        // S0.16: Validate production secrets — crashes at startup if placeholder secrets detected
        builder.ValidateProductionSecrets();

        // Database targeting safeguards — ensures tests never execute against SCRIPE_SHARED
        builder.ValidateDatabaseTargetingSafeguards();

        // Initialize platform diagnostics with branding (must be before AddScripeObservability)
        var brandingServiceName = builder.Configuration["Branding:ServiceName"] ?? "SCRIPE";
        var brandingMetricsPrefix = builder.Configuration["Branding:MetricsPrefix"] ?? "scripe";
        Core.Infrastructure.Observability.ScripeDiagnostics.Initialize(
            brandingServiceName,
            brandingMetricsPrefix
        );
    }

    /// <summary>
    /// Configures Kestrel server limits and disables the <c>Server</c> response banner.
    /// </summary>
    public static void ConfigureKestrelOptions(KestrelServerOptions options)
    {
        options.AddServerHeader = false;
        options.Limits.MaxRequestBodySize = 55 * 1024 * 1024; // 55 MB (supports 50MB video upload)
        options.Limits.MaxConcurrentConnections = 1000;
        options.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(30);
        options.Limits.MaxRequestHeaderCount = 100;
        options.Limits.MaxRequestHeadersTotalSize = 32 * 1024;
        options.Limits.MaxRequestLineSize = 8 * 1024;
        options.Limits.KeepAliveTimeout = TimeSpan.FromSeconds(120);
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
        if (filePath == null)
            return;

        try
        {
            var lines = System.IO.File.ReadAllLines(filePath);
            var dict = new System.Collections.Generic.Dictionary<string, string?>(
                StringComparer.OrdinalIgnoreCase
            );
            foreach (var line in lines)
            {
                var trimmed = line.Trim();
                if (string.IsNullOrWhiteSpace(trimmed) || trimmed.StartsWith("#"))
                    continue;

                var parts = trimmed.Split('=', 2);
                if (parts.Length != 2)
                    continue;

                var key = parts[0].Trim();
                var val = parts[1].Trim();

                if (val.Length >= 2)
                {
                    if (
                        (val.StartsWith("\"") && val.EndsWith("\""))
                        || (val.StartsWith("'") && val.EndsWith("'"))
                    )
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
                else if (
                    key.Equals("REDIS_CONNECTION_STRING", StringComparison.OrdinalIgnoreCase)
                    || key.Equals(
                        "CACHE_REDIS_CONNECTION_STRING",
                        StringComparison.OrdinalIgnoreCase
                    )
                )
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

    /// <summary>
    /// Parses active database connection details from configuration in a provider-agnostic manner.
    /// </summary>
    public static (
        string Database,
        string Server,
        int Port,
        string Provider,
        string Mode
    ) GetActiveDatabaseTarget(IConfiguration configuration)
    {
        var connectionString =
            configuration.GetSection("Database")["ConnectionString"]
            ?? configuration.GetConnectionString("DefaultConnection")
            ?? string.Empty;

        var provider = configuration.GetSection("Database")["Provider"] ?? "PostgreSql";
        var mode = configuration.GetSection("Database")["Mode"] ?? "Single";

        string database = string.Empty;
        string server = "localhost";
        int port = 5432;

        if (!string.IsNullOrWhiteSpace(connectionString))
        {
            try
            {
                var csBuilder = new System.Data.Common.DbConnectionStringBuilder
                {
                    ConnectionString = connectionString,
                };

                if (
                    csBuilder.TryGetValue("Database", out var dbVal)
                    || csBuilder.TryGetValue("Initial Catalog", out dbVal)
                )
                {
                    database = dbVal?.ToString() ?? string.Empty;
                }

                if (
                    csBuilder.TryGetValue("Host", out var hostVal)
                    || csBuilder.TryGetValue("Server", out hostVal)
                    || csBuilder.TryGetValue("Data Source", out hostVal)
                )
                {
                    server = hostVal?.ToString() ?? "localhost";
                }

                if (
                    csBuilder.TryGetValue("Port", out var portVal)
                    && int.TryParse(portVal?.ToString(), out var parsedPort)
                )
                {
                    port = parsedPort;
                }
            }
            catch
            {
                var dbMatch = MyRegex().Match(connectionString);
                if (dbMatch.Success)
                    database = dbMatch.Groups[1].Value.Trim();

                var hostMatch = MyRegex1().Match(connectionString);
                if (hostMatch.Success)
                    server = hostMatch.Groups[1].Value.Trim();

                var portMatch = MyRegex2().Match(connectionString);
                if (portMatch.Success && int.TryParse(portMatch.Groups[1].Value, out var p))
                    port = p;
            }
        }

        return (database, server, port, provider, mode);
    }

    /// <summary>
    /// Validates that test executions (E2E, Acceptance, Testing environment) never target SCRIPE_SHARED
    /// or any shared production database. Fails closed immediately at startup if a violation is detected.
    /// </summary>
    public static void ValidateDatabaseTargetingSafeguards(this WebApplicationBuilder builder)
    {
        var config = builder.Configuration;
        var env = builder.Environment;

        var isTestEnvironment =
            env.IsEnvironment("Testing")
            || env.IsEnvironment("Test")
            || env.IsEnvironment("UAT")
            || string.Equals(
                Environment.GetEnvironmentVariable("SCRIPE_TEST_SUITE"),
                "true",
                StringComparison.OrdinalIgnoreCase
            )
            || string.Equals(
                Environment.GetEnvironmentVariable("E2E_SAFEGUARD_MODE"),
                "true",
                StringComparison.OrdinalIgnoreCase
            )
            || string.Equals(
                config["E2E_SAFEGUARD_MODE"],
                "true",
                StringComparison.OrdinalIgnoreCase
            )
            || string.Equals(
                Environment.GetEnvironmentVariable("SCRIPE_E2E_TEST"),
                "true",
                StringComparison.OrdinalIgnoreCase
            )
            || string.Equals(
                Environment.GetEnvironmentVariable("PLAYWRIGHT_TEST"),
                "true",
                StringComparison.OrdinalIgnoreCase
            );

        var (database, server, port, provider, mode) = GetActiveDatabaseTarget(config);

        if (string.IsNullOrWhiteSpace(database))
        {
            return;
        }

        // Rule 1: Under NO circumstances may any test suite or test execution target SCRIPE_SHARED
        if (
            isTestEnvironment
            && string.Equals(database, "SCRIPE_SHARED", StringComparison.OrdinalIgnoreCase)
        )
        {
            throw new InvalidOperationException(
                $"[CRITICAL DATABASE TARGETING SAFEGUARD] Test execution detected (Environment: '{env.EnvironmentName}', TestFlags: active), "
                    + $"but target database is '{database}'. Acceptance, E2E, and automated tests are STRICTLY PROHIBITED from executing against '{database}'. "
                    + "You must configure an isolated test database (e.g., 'SCRIPE_UAT'). Server startup aborted."
            );
        }

        // Rule 2: If explicitly running in Testing/UAT environment or test suite mode, require an authorized test database
        if (isTestEnvironment)
        {
            var isAuthorizedTestDb =
                database.Equals("SCRIPE_UAT", StringComparison.OrdinalIgnoreCase)
                || database.EndsWith("_UAT", StringComparison.OrdinalIgnoreCase)
                || database.EndsWith("_TEST", StringComparison.OrdinalIgnoreCase)
                || database.EndsWith("_TESTING", StringComparison.OrdinalIgnoreCase);

            if (!isAuthorizedTestDb)
            {
                throw new InvalidOperationException(
                    $"[CRITICAL DATABASE TARGETING SAFEGUARD] Test execution detected, but target database '{database}' is not recognized as an authorized isolated test database. "
                        + "Authorized test databases must be named 'SCRIPE_UAT' or end with '_UAT', '_TEST', or '_TESTING'. Server startup aborted."
                );
            }
        }
    }

    [System.Text.RegularExpressions.GeneratedRegex(
        @"(?:Database|Initial Catalog)=([^;]+)",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase,
        "en-US"
    )]
    private static partial System.Text.RegularExpressions.Regex MyRegex();

    [System.Text.RegularExpressions.GeneratedRegex(
        @"(?:Host|Server|Data Source)=([^;]+)",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase,
        "en-US"
    )]
    private static partial System.Text.RegularExpressions.Regex MyRegex1();

    [System.Text.RegularExpressions.GeneratedRegex(
        @"Port=(\d+)",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase,
        "en-US"
    )]
    private static partial System.Text.RegularExpressions.Regex MyRegex2();
}
