namespace Core.Infrastructure.Architecture;

using Core.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

/// <summary>
/// Unified runner that discovers all registered <see cref="IModuleDevDataSeeder"/> instances via DI
/// and runs them in strict dependency order (<see cref="IModuleDevDataSeeder.Order"/> ascending,
/// tie-broken deterministically by <see cref="IModuleDevDataSeeder.ModuleName"/>).
/// </summary>
public class DevDataSeederRunner
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<DevDataSeederRunner> _logger;
    private readonly IHostEnvironment? _hostEnvironment;
    private readonly IConfiguration? _configuration;

    public DevDataSeederRunner(
        IServiceProvider serviceProvider,
        ILogger<DevDataSeederRunner> logger,
        IHostEnvironment? hostEnvironment = null,
        IConfiguration? configuration = null
    )
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
        _hostEnvironment = hostEnvironment;
        _configuration = configuration;
    }

    /// <summary>
    /// Executes all or targeted module dev seeders in ordered sequence.
    /// Fails closed if the current environment is Production or not in the authorized non-production allowlist.
    /// </summary>
    public async Task RunDevSeedersAsync(
        string? targetModule = null,
        CancellationToken ct = default
    )
    {
        var env = _hostEnvironment ?? _serviceProvider.GetService<IHostEnvironment>();
        var config = _configuration ?? _serviceProvider.GetService<IConfiguration>();
        SeedingEnvironmentGuard.EnsureDevSeedingAllowed(env, config);

        using (SeedingScope.Begin())
        {
            using var scope = _serviceProvider.CreateScope();
            var seeders = scope
                .ServiceProvider.GetServices<IModuleDevDataSeeder>()
                .OrderBy(s => s.Order)
                .ThenBy(s => s.ModuleName, StringComparer.OrdinalIgnoreCase)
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

                if (seeders.Count == 0)
                {
                    throw new InvalidOperationException(
                        $"No active IModuleDevDataSeeder registration matched target module '{targetModule}'."
                    );
                }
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
                ct.ThrowIfCancellationRequested();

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
                catch (OperationCanceledException)
                {
                    sw.Stop();
                    _logger.LogWarning(
                        "  [DevSeeder] {ModuleName} canceled after {Elapsed:F2}s.",
                        seeder.ModuleName,
                        sw.Elapsed.TotalSeconds
                    );
                    throw;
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
