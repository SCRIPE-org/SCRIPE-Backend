using Core.Infrastructure.Architecture;
using Core.Infrastructure.RowLevelSecurity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence;

/// <summary>
/// Startup orchestration partial handling module seeders, target module filtering,
/// and environment-guarded development data seeding.
/// </summary>
public partial class DatabaseSeeder
{
    private async Task RunModuleSeedersAsync(
        IServiceProvider scopedServices,
        string? targetModule,
        CancellationToken cancellationToken
    )
    {
        // When targeting Identity specifically, only Identity core seeding runs (handled above).
        if (
            !string.IsNullOrWhiteSpace(targetModule)
            && targetModule.Equals("Identity", StringComparison.OrdinalIgnoreCase)
        )
        {
            return;
        }

        var moduleSeeders = scopedServices
            .GetServices<IModuleSeeder>()
            .OrderBy(s => s.Order)
            .ThenBy(s => s.ModuleName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (!string.IsNullOrWhiteSpace(targetModule))
        {
            moduleSeeders = moduleSeeders
                .Where(s => s.ModuleName.Equals(targetModule, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        if (moduleSeeders.Count == 0)
        {
            return;
        }

        _logger.LogInformation(
            "Executing {Count} registered module seeder(s)...",
            moduleSeeders.Count
        );

        foreach (var moduleSeeder in moduleSeeders)
        {
            cancellationToken.ThrowIfCancellationRequested();

            _logger.LogInformation(
                "Executing module seeder: {ModuleName} (Order: {Order})...",
                moduleSeeder.ModuleName,
                moduleSeeder.Order
            );

            try
            {
                await moduleSeeder.SeedAsync(scopedServices, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                _logger.LogWarning(
                    "Module seeder {ModuleName} (Order: {Order}) execution was canceled.",
                    moduleSeeder.ModuleName,
                    moduleSeeder.Order
                );
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Module seeder {ModuleName} (Order: {Order}) failed during execution. Aborting remaining seeders.",
                    moduleSeeder.ModuleName,
                    moduleSeeder.Order
                );
                throw;
            }
        }
    }

    private async Task RunDevSeedersIfRequestedAsync(
        IServiceProvider scopedServices,
        string[] args,
        string? targetModule,
        CancellationToken cancellationToken
    )
    {
        if (!IsDevSeedRequested(args))
        {
            return;
        }

        // Fail closed in Production and any non-allowlisted environment
        SeedingEnvironmentGuard.EnsureDevSeedingAllowed(_environment, _configuration);

        if (
            args.Contains("--seed-after-update", StringComparer.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(targetModule)
            && !scopedServices
                .GetServices<IModuleDevDataSeeder>()
                .Any(s => s.ModuleName.Equals(targetModule, StringComparison.OrdinalIgnoreCase))
        )
        {
            _logger.LogInformation("No development seeder registered for {Module}.", targetModule);
            return;
        }

        _logger.LogInformation(
            "Opt-in dev seeding requested (Environment: {Env}, TargetModule: {Target})...",
            _environment.EnvironmentName,
            targetModule ?? "ALL"
        );

        var runner = scopedServices.GetRequiredService<DevDataSeederRunner>();
        await runner.RunDevSeedersAsync(targetModule, cancellationToken);
    }

    private bool IsDevSeedRequested(string[] args)
    {
        var isDevSeedCli = Array.Exists(args, arg =>
            arg.Equals("--seed-dev", StringComparison.OrdinalIgnoreCase)
            || arg.StartsWith("--seed-dev=", StringComparison.OrdinalIgnoreCase)
        );

        var isDevSeedConfig =
            _configuration.GetValue<bool>("SeedDatabase:SeedDevData", false)
            || _configuration.GetValue<bool>("SeedDatabase:IncludeDevData", false);

        return isDevSeedCli
            || (
                !args.Contains("--seed-after-update", StringComparer.OrdinalIgnoreCase)
                && isDevSeedConfig
            );
    }

    private string? ResolveTargetModule(string[] args)
    {
        var devModuleArg = Array.Find(args, arg =>
            arg.StartsWith("--seed-dev=", StringComparison.OrdinalIgnoreCase)
        );
        if (!string.IsNullOrWhiteSpace(devModuleArg))
        {
            var parts = devModuleArg.Split('=', 2);
            if (parts.Length == 2 && !string.IsNullOrWhiteSpace(parts[1]))
            {
                return parts[1].Trim();
            }
        }

        var moduleArg = Array.Find(args, arg =>
            arg.StartsWith("--seed-module=", StringComparison.OrdinalIgnoreCase)
        );
        if (!string.IsNullOrWhiteSpace(moduleArg))
        {
            var parts = moduleArg.Split('=', 2);
            if (parts.Length == 2 && !string.IsNullOrWhiteSpace(parts[1]))
            {
                return parts[1].Trim();
            }
        }

        if (args.Contains("--seed-after-update", StringComparer.OrdinalIgnoreCase))
        {
            return null;
        }

        var configuredTarget = _configuration.GetValue<string?>("SeedDatabase:TargetModule", null);
        return string.IsNullOrWhiteSpace(configuredTarget) ? null : configuredTarget.Trim();
    }

    private static void ValidateTargetModule(
        IServiceProvider scopedServices,
        string? targetModule,
        bool isDevSeedRequested,
        bool afterUpdate
    )
    {
        if (string.IsNullOrWhiteSpace(targetModule))
        {
            return;
        }

        if (targetModule.Equals("Identity", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var hasModuleSeeder = scopedServices
            .GetServices<IModuleSeeder>()
            .Any(s => s.ModuleName.Equals(targetModule, StringComparison.OrdinalIgnoreCase));

        var hasDevSeeder =
            isDevSeedRequested
            && scopedServices
                .GetServices<IModuleDevDataSeeder>()
                .Any(s => s.ModuleName.Equals(targetModule, StringComparison.OrdinalIgnoreCase));

        if (!hasModuleSeeder && !hasDevSeeder)
        {
            // A migrated context need not own any seed data. Keep typos and disabled
            // modules fatal, and keep standalone seed command validation unchanged.
            if (
                afterUpdate
                && scopedServices
                    .GetServices<RlsDbContextRegistration>()
                    .Any(r => r.ModuleName.Equals(targetModule, StringComparison.OrdinalIgnoreCase))
            )
            {
                return;
            }

            throw new InvalidOperationException(
                $"Unknown target module '{targetModule}' specified for seeding. No matching module seeder is registered."
            );
        }
    }
}
