using Core.Infrastructure.Architecture;

namespace API.Extensions;

/// <summary>
/// Extension methods for CLI seed mode.
/// Keeps Program.cs clean — all seed orchestration logic lives here.
///
/// Usage in Program.cs:
///   if (app.ShouldRunSeeders(args))
///   {
///       await app.RunSeedersAsync(args);
///       return;
///   }
///
/// CLI mapping:
///   nexora db seed                   → dotnet run -- --seed
///   nexora db seed --dev             → dotnet run -- --seed --seed-dev
///   nexora db seed -m Identity       → dotnet run -- --seed --seed-module=Identity
///   nexora db seed --dev -m Identity → dotnet run -- --seed --seed-dev --seed-module=Identity
/// </summary>
public static class SeedCommandExtensions
{
    /// <summary>
    /// Check if the application was launched in seed mode (--seed flag present).
    /// </summary>
    public static bool ShouldRunSeeders(this WebApplication app, string[] args)
    {
        return args.Contains("--seed");
    }

    /// <summary>
    /// Execute all registered IModuleSeeder instances, respecting module filter and dev mode.
    /// After completion, the application should exit (do NOT start the web server).
    /// </summary>
    public static async Task RunSeedersAsync(this WebApplication app, string[] args)
    {
        var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("SeedCommand");
        logger.LogInformation("CLI seed mode activated");

        // Parse flags
        var targetModule = args
            .FirstOrDefault(a => a.StartsWith("--seed-module=", StringComparison.OrdinalIgnoreCase))
            ?.Split('=', 2)[1];

        var includeDev = args.Contains("--seed-dev");

        // Discover all registered module seeders, ordered by priority
        var seeders = app.Services
            .GetServices<IModuleSeeder>()
            .OrderBy(s => s.Order)
            .ToList();

        if (seeders.Count == 0)
        {
            logger.LogWarning("No IModuleSeeder implementations found — nothing to seed");
            return;
        }

        // Filter by module if specified
        if (!string.IsNullOrEmpty(targetModule))
        {
            seeders = seeders
                .Where(s => s.ModuleName.Equals(targetModule, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (seeders.Count == 0)
            {
                logger.LogError("Module '{Module}' has no registered IModuleSeeder", targetModule);
                return;
            }
        }

        logger.LogInformation(
            "Running seeders for {Count} module(s): {Modules}",
            seeders.Count,
            string.Join(", ", seeders.Select(s => s.ModuleName)));

        // Execute each module's seeder in order
        foreach (var seeder in seeders)
        {
            try
            {
                logger.LogInformation("┌── Seeding module: {Module} (order: {Order})", seeder.ModuleName, seeder.Order);

                if (includeDev)
                {
                    await seeder.SeedDevAsync(app.Services);
                }
                else
                {
                    await seeder.SeedAsync(app.Services);
                }

                logger.LogInformation("└── {Module} seeding complete ✅", seeder.ModuleName);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "└── {Module} seeding FAILED ❌", seeder.ModuleName);
                throw; // Fail fast — partial seeding is dangerous
            }
        }

        logger.LogInformation("All seeders complete — exiting");
    }
}
