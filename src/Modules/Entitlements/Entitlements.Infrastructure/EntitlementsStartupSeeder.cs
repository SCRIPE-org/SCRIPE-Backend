
using Core.Infrastructure.Architecture;
using Entitlements.Infrastructure.Persistence;
using Entitlements.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure;

/// <summary>
/// Entitlements module startup seeder — runs FeatureSeeder on application startup.
/// Registered as IModuleSeeder and IHostedService in DependencyInjection.
/// </summary>
public class EntitlementsStartupSeeder : IModuleSeeder, IHostedService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<EntitlementsStartupSeeder> _logger;
    private readonly IConfiguration _configuration;
    private readonly IHostEnvironment _environment;

    public EntitlementsStartupSeeder(
        IServiceProvider serviceProvider,
        ILogger<EntitlementsStartupSeeder> logger,
        IConfiguration configuration,
        IHostEnvironment environment
    )
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
        _configuration = configuration;
        _environment = environment;
    }

    public string ModuleName => "Entitlements";
    public int Order => 10;

    public async Task SeedAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        if (ct.IsCancellationRequested) return;

        try
        {
            using (var scope = serviceProvider.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<EntitlementsDbContext>();
                _logger.LogInformation("Applying pending Entitlements migrations...");
                await context.Database.MigrateAsync(ct);
            }

            _logger.LogInformation("Entitlements module startup: Seeding features...");
            await FeatureSeeder.SeedAsync(serviceProvider);

            _logger.LogInformation("Entitlements module startup: Seeding default editions...");
            await EditionSeeder.SeedAsync(serviceProvider);

            _logger.LogInformation("Entitlements module startup: Seeding onboarding questions...");
            await OnboardingQuestionSeeder.SeedAsync(serviceProvider);

            _logger.LogInformation("Entitlements module startup: Seeding onboarding recommendation rules...");
            await OnboardingRecommendationRuleSeeder.SeedAsync(serviceProvider);

            _logger.LogInformation("Entitlements module startup: Seeding Connect platform settings...");
            await ConnectSettingsSeeder.SeedAsync(serviceProvider);

            _logger.LogInformation("Entitlements module startup: Seeding signup welcome + trust content...");
            await SignupWelcomeContentSeeder.SeedAsync(serviceProvider);

            var includeDevData = _configuration.GetValue<bool>("SeedDatabase:IncludeDevData", false);
            if (includeDevData)
            {
                if (_environment.IsProduction())
                {
                    _logger.LogWarning(
                        "SeedDatabase:IncludeDevData is true but environment is Production. Skipping dev sample leads.");
                }
                else
                {
                    _logger.LogInformation("Entitlements module startup: Seeding dev sample leads (IncludeDevData=true)...");
                    await DevLeadSeeder.SeedAsync(serviceProvider);
                }
            }

            _logger.LogInformation("Entitlements module startup complete ✅");
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("Entitlements seeding operation was canceled due to host shutdown.");
        }
    }

    public Task SeedDevAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        return SeedAsync(serviceProvider, ct);
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var isCliSeedMode = System.Array.Exists(
            System.Environment.GetCommandLineArgs(),
            arg => arg.StartsWith("--seed", System.StringComparison.OrdinalIgnoreCase)
        );

        var isSeedingEnabled = _configuration.GetValue<bool>("SeedDatabase:Enabled", true)
            || isCliSeedMode;

        if (!isSeedingEnabled)
        {
            _logger.LogInformation("Database seeding is disabled in configuration. Skipping Entitlements data seed.");
            return;
        }

        // In CLI seed mode, DatabaseSeeder will orchestrate calling IModuleSeeder.SeedAsync
        if (!isCliSeedMode)
        {
            await SeedAsync(_serviceProvider, cancellationToken);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
