using System;
using System.Threading;
using System.Threading.Tasks;
using Identity.Infrastructure.Persistence;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace API.Extensions;

/// <summary>
/// CLI Database Seeding Extension — handles execution when ASP.NET Core is started with --seed argument.
/// Runs DatabaseSeeder in an isolated scope and bypasses starting Kestrel web server listener.
/// </summary>
public static class SeedingExtensions
{
    /// <summary>
    /// Checks whether the CLI --seed flag was passed, executes the master DatabaseSeeder if present,
    /// and returns true so Program.cs can exit cleanly without launching Kestrel.
    /// </summary>
    public static async Task<bool> ExecuteCliSeedModeAsync(this WebApplication app, string[] args)
    {
        var isUatSeedMode = Array.Exists(
            args,
            arg => string.Equals(arg, "--seed-uat-academy", StringComparison.OrdinalIgnoreCase)
        );

        if (isUatSeedMode)
        {
            if (!app.Environment.IsDevelopment() &&
                !app.Environment.EnvironmentName.Equals("Testing", StringComparison.OrdinalIgnoreCase) &&
                !app.Environment.EnvironmentName.Equals("UAT", StringComparison.OrdinalIgnoreCase))
            {
                Console.Error.WriteLine($"[FATAL] Academy UAT provisioning is prohibited in environment '{app.Environment.EnvironmentName}'.");
                Environment.Exit(1);
                return true;
            }

            try
            {
                using (var scope = app.Services.CreateScope())
                {
                    await API.Seeding.AcademyUatEnvironmentProvisioner.ProvisionAsync(scope.ServiceProvider, CancellationToken.None, force: true);
                }

                Console.WriteLine("[INFO] Academy UAT provisioning completed successfully via CLI.");
                Environment.Exit(0);
                return true;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[FATAL] Academy UAT provisioning failed: {ex.Message}");
                Environment.Exit(1);
                throw;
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

        try
        {
            using (var scope = app.Services.CreateScope())
            {
                var seeder = scope.ServiceProvider.GetRequiredService<DatabaseSeeder>();
                await seeder.StartAsync(CancellationToken.None);
            }

            Environment.Exit(0);
            return true;
        }
        catch (Exception)
        {
            Environment.Exit(1);
            throw;
        }
    }
}
