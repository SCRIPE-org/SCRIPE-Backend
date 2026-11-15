using Core.Infrastructure.Architecture;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence;

/// <summary>
/// Startup orchestration partial delegating module seeders and targeted development data seeding.
/// </summary>
public partial class DatabaseSeeder
{
    private async Task RunModuleSeedersAsync(
        IServiceProvider scopedServices,
        CancellationToken cancellationToken
    )
    {
        // ── 9. Module Seeders — discover and run all registered IModuleSeeder instances ──────
        var moduleSeeders = scopedServices
            .GetServices<IModuleSeeder>()
            .OrderBy(s => s.Order)
            .ToList();

        if (moduleSeeders.Count == 0)
        {
            return;
        }

        _logger.LogInformation(
            "Executing {Count} registered module seeders...",
            moduleSeeders.Count
        );
        foreach (var moduleSeeder in moduleSeeders)
        {
            if (cancellationToken.IsCancellationRequested)
                break;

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
                    "Module seeder {ModuleName} execution was canceled.",
                    moduleSeeder.ModuleName
                );
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Module seeder {ModuleName} failed during execution.",
                    moduleSeeder.ModuleName
                );
            }
        }
    }

    private async Task RunDevSeedersIfRequestedAsync(
        IServiceProvider scopedServices,
        string[] args,
        CancellationToken cancellationToken
    )
    {
        // ── 10. Development Data Seeders (Opt-in only) ───────────────────────
        // Dev seed data does NOT run by default.
        // It requires an explicit flag (--seed-dev or --seed-dev=<Mod>)
        // or configuration setting: SeedDatabase:SeedDevData = true (or SeedDatabase:IncludeDevData = true).
        var isDevSeedCli = Array.Exists(
            args,
            arg =>
                arg.Equals("--seed-dev", StringComparison.OrdinalIgnoreCase)
                || arg.StartsWith("--seed-dev=", StringComparison.OrdinalIgnoreCase)
        );

        var isDevSeedConfig =
            _configuration.GetValue<bool>("SeedDatabase:SeedDevData", false)
            || _configuration.GetValue<bool>("SeedDatabase:IncludeDevData", false);

        if (!isDevSeedCli && !isDevSeedConfig)
        {
            return;
        }

        var devSeedTargetModule = ResolveDevSeedTargetModule(args, isDevSeedCli, isDevSeedConfig);

        _logger.LogInformation(
            "Opt-in dev seeding requested (CLI: {IsCli}, Config: {IsConfig}, TargetModule: {Target})...",
            isDevSeedCli,
            isDevSeedConfig,
            devSeedTargetModule ?? "ALL"
        );

        var runner = scopedServices.GetService<DevDataSeederRunner>();
        if (runner != null)
        {
            await runner.RunDevSeedersAsync(devSeedTargetModule, cancellationToken);
        }
        else
        {
            _logger.LogWarning(
                "DevDataSeederRunner is not registered in DI container. Skipping dev seed execution."
            );
        }
    }

    private string? ResolveDevSeedTargetModule(
        string[] args,
        bool isDevSeedCli,
        bool isDevSeedConfig
    )
    {
        var devModuleArg = Array.Find(
            args,
            arg => arg.StartsWith("--seed-dev=", StringComparison.OrdinalIgnoreCase)
        );
        if (!string.IsNullOrWhiteSpace(devModuleArg))
        {
            var parts = devModuleArg.Split('=', 2);
            if (parts.Length == 2 && !string.IsNullOrWhiteSpace(parts[1]))
            {
                return parts[1].Trim();
            }
        }
        else if (isDevSeedCli)
        {
            var moduleArg = Array.Find(
                args,
                arg => arg.StartsWith("--seed-module=", StringComparison.OrdinalIgnoreCase)
            );
            if (!string.IsNullOrWhiteSpace(moduleArg))
            {
                var parts = moduleArg.Split('=', 2);
                if (parts.Length == 2 && !string.IsNullOrWhiteSpace(parts[1]))
                {
                    return parts[1].Trim();
                }
            }
        }

        return isDevSeedConfig
            ? _configuration.GetValue<string?>("SeedDatabase:TargetModule", null)
            : null;
    }
}
