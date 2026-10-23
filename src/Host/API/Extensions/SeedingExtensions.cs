using Identity.Infrastructure.Persistence;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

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
