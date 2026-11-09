namespace Core.Infrastructure.Architecture;

using Core.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

/// <summary>
/// Unified runner that discovers all registered IModuleDevDataSeeder instances via DI
/// and runs them in strict dependency order (Order ascending).
/// </summary>
public class DevDataSeederRunner
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<DevDataSeederRunner> _logger;

    public DevDataSeederRunner(
        IServiceProvider serviceProvider,
        ILogger<DevDataSeederRunner> logger
    )
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    /// <summary>
    /// Executes all or targeted module dev seeders in ordered sequence.
    /// </summary>
    public async Task RunDevSeedersAsync(
        string? targetModule = null,
        CancellationToken ct = default
    )
    {
        using (SeedingScope.Begin())
        {
            using var scope = _serviceProvider.CreateScope();
            var seeders = scope
                .ServiceProvider.GetServices<IModuleDevDataSeeder>()
                .OrderBy(s => s.Order)
                .ToList();

            if (!string.IsNullOrWhiteSpace(targetModule))
            {
                seeders = seeders
                    .Where(s =>
                        s.ModuleName.Equals(targetModule, StringComparison.OrdinalIgnoreCase)
                    )
                    .ToList();
                _logger.LogInformation(
                    "Filtering dev seeders for target module: {Module} ({Count} matched)",
                    targetModule,
                    seeders.Count
                );
            }
            else
            {
                _logger.LogInformation(
                    "Discovered {Count} registered module dev data seeders",
                    seeders.Count
                );
            }

            if (seeders.Count == 0)
            {
                _logger.LogWarning("No IModuleDevDataSeeder registrations matched the request.");
                return;
            }

            var totalStopwatch = System.Diagnostics.Stopwatch.StartNew();

            foreach (var seeder in seeders)
            {
                if (ct.IsCancellationRequested)
                {
                    _logger.LogWarning("Dev data seeding cancelled.");
                    break;
                }

                _logger.LogInformation(
                    "══════════════════════════════════════════════════════════"
                );
                _logger.LogInformation(
                    "  [DevSeeder] Running {ModuleName} (Order: {Order})",
                    seeder.ModuleName,
                    seeder.Order
                );
                _logger.LogInformation(
                    "══════════════════════════════════════════════════════════"
                );

                var sw = System.Diagnostics.Stopwatch.StartNew();
                try
                {
                    await seeder.SeedDevAsync(scope.ServiceProvider, ct);
                    sw.Stop();
                    _logger.LogInformation(
                        "  [DevSeeder] {ModuleName} Complete in {Elapsed:F2}s ✅",
                        seeder.ModuleName,
                        sw.Elapsed.TotalSeconds
                    );
                }
                catch (Exception ex)
                {
                    sw.Stop();
                    _logger.LogError(
                        ex,
                        "  [DevSeeder] {ModuleName} FAILED after {Elapsed:F2}s ❌: {Message}",
                        seeder.ModuleName,
                        sw.Elapsed.TotalSeconds,
                        ex.Message
                    );
                    throw;
                }
            }

            totalStopwatch.Stop();
            _logger.LogInformation("══════════════════════════════════════════════════════════");
            _logger.LogInformation(
                "  ALL DEV DATA SEEDING FINISHED in {Elapsed:F2}s",
                totalStopwatch.Elapsed.TotalSeconds
            );
            _logger.LogInformation("══════════════════════════════════════════════════════════");
        }
    }
}
