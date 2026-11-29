using Core.Infrastructure.Architecture;
using Identity.Infrastructure.Persistence;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace API.Extensions;

/// <summary>
/// CLI Database Seeding Extension — handles execution when ASP.NET Core is started with --seed argument.
/// Runs DatabaseSeeder in an isolated scope and bypasses starting Kestrel web server listener.
/// </summary>
public static class SeedingExtensions
{
    /// <summary>
    /// Validates seeding environment safety before any database connection, schema initialization,
    /// or Kestrel startup occurs. In CLI <c>--seed*</c> mode, failures are logged cleanly,
    /// <see cref="Environment.ExitCode"/> is set to <c>1</c>, the host is disposed, and <c>true</c>
    /// is returned so startup aborts immediately without touching any database.
    /// </summary>
    public static async Task<bool> AbortIfUnsafeCliSeedingAsync(
        this WebApplication app,
        string[] args
    )
    {
        var isCliSeedMode = Array.Exists(
            args,
            arg => arg.StartsWith("--seed", StringComparison.OrdinalIgnoreCase)
        );

        try
        {
            SeedingEnvironmentGuard.EnsureNoForbiddenFlagsInProduction(
                app.Environment,
                app.Configuration,
                args
            );
            return false;
        }
        catch (Exception ex) when (isCliSeedMode)
        {
            var logger = app
                .Services.GetRequiredService<ILoggerFactory>()
                .CreateLogger("SCRIPE.CliSeed");
            logger.LogCritical(
                ex,
                "CLI database seeding blocked by environment safety guard: {Message}",
                ex.Message
            );
            await Console.Error.WriteLineAsync($"[SCRIPE SEED ERROR] {ex.Message}");
            Environment.ExitCode = 1;
            await app.DisposeAsync();
            return true;
        }
    }

    /// <summary>
    /// Checks whether a CLI --seed* flag was passed, executes the master DatabaseSeeder if present,
    /// sets <see cref="Environment.ExitCode"/> (0 on success, 1 on failure), disposes the host cleanly,
    /// and returns true so Program.cs can exit without launching Kestrel.
    /// </summary>
    public static async Task<bool> ExecuteCliSeedModeAsync(this WebApplication app, string[] args)
    {
        var isUatSeedMode = Array.Exists(
            args,
            arg => string.Equals(arg, "--seed-uat-academy", StringComparison.OrdinalIgnoreCase)
        );

        if (isUatSeedMode)
        {
            var uatLogger = app
                .Services.GetRequiredService<ILoggerFactory>()
                .CreateLogger("SCRIPE.CliSeed");
            try
            {
                SeedingEnvironmentGuard.EnsureDevSeedingAllowed(
                    app.Environment,
                    app.Configuration
                );
                using (var scope = app.Services.CreateScope())
                {
                    await API.Seeding.AcademyUatEnvironmentProvisioner.ProvisionAsync(
                        scope.ServiceProvider,
                        CancellationToken.None,
                        force: true
                    );
                }

                uatLogger.LogInformation(
                    "Academy UAT provisioning completed successfully via CLI."
                );
                Environment.ExitCode = 0;
                await app.DisposeAsync();
                return true;
            }
            catch (Exception ex)
            {
                uatLogger.LogCritical(
                    ex,
                    "Academy UAT provisioning failed: {Message}",
                    ex.Message
                );
                await Console.Error.WriteLineAsync($"[SCRIPE SEED ERROR] {ex.Message}");
                Environment.ExitCode = 1;
                await app.DisposeAsync();
                return true;
            }
        }

        var isCliSeedMode = Array.Exists(
            args,
            arg => arg.StartsWith("--seed", StringComparison.OrdinalIgnoreCase)
        );

        if (!isCliSeedMode)
        {
            return false;
        }

        var logger = app
            .Services.GetRequiredService<ILoggerFactory>()
            .CreateLogger("SCRIPE.CliSeed");

        try
        {
            using (var scope = app.Services.CreateScope())
            {
                var seeder = scope.ServiceProvider.GetRequiredService<DatabaseSeeder>();
                await seeder.ExecuteAsync(args, CancellationToken.None);
            }

            Environment.ExitCode = 0;
            await app.DisposeAsync();
            return true;
        }
        catch (Exception ex)
        {
            logger.LogCritical(ex, "CLI database seeding failed: {Message}", ex.Message);
            await Console.Error.WriteLineAsync($"[SCRIPE SEED ERROR] {ex.Message}");
            Environment.ExitCode = 1;
            await app.DisposeAsync();
            return true;
        }
    }
}
