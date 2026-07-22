
using Entitlements.Infrastructure.Persistence.Seeding;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure;

/// <summary>
/// Entitlements module startup seeder — runs FeatureSeeder on application startup.
/// Registered as IHostedService in DependencyInjection.
/// </summary>
public class EntitlementsStartupSeeder : IHostedService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<EntitlementsStartupSeeder> _logger;
    private readonly IConfiguration _configuration;
    private readonly IHostEnvironment _environment;
    private readonly IHostApplicationLifetime _lifetime;

    public EntitlementsStartupSeeder(
        IServiceProvider serviceProvider,
        ILogger<EntitlementsStartupSeeder> logger,
        IConfiguration configuration,
        IHostEnvironment environment,
        IHostApplicationLifetime lifetime
    )
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
        _configuration = configuration;
        _environment = environment;
        _lifetime = lifetime;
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
            if (isCliSeedMode)
            {
                _lifetime.StopApplication();
            }
            return;
        }

        _logger.LogInformation("Entitlements module startup: Seeding features...");
        await FeatureSeeder.SeedAsync(_serviceProvider);

        _logger.LogInformation("Entitlements module startup: Seeding default editions...");
        await EditionSeeder.SeedAsync(_serviceProvider);

        _logger.LogInformation("Entitlements module startup: Seeding onboarding questions...");
        await OnboardingQuestionSeeder.SeedAsync(_serviceProvider);

        _logger.LogInformation("Entitlements module startup: Seeding onboarding recommendation rules...");
        await OnboardingRecommendationRuleSeeder.SeedAsync(_serviceProvider);

        _logger.LogInformation("Entitlements module startup: Seeding Connect platform settings...");
        await ConnectSettingsSeeder.SeedAsync(_serviceProvider);

        _logger.LogInformation("Entitlements module startup: Seeding signup welcome + trust content...");
        await SignupWelcomeContentSeeder.SeedAsync(_serviceProvider);

        // Subscription seeding — DISABLED (subscriptions assigned via UI)
        // _logger.LogInformation("Entitlements module startup: Seeding tenant subscriptions...");
        // await SubscriptionSeeder.SeedAsync(_serviceProvider);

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
                await DevLeadSeeder.SeedAsync(_serviceProvider);
            }
        }

        _logger.LogInformation("Entitlements module startup complete.");

        if (isCliSeedMode && !System.Array.Exists(System.Environment.GetCommandLineArgs(), arg => arg.Equals("MODULE_NAME=Identity", System.StringComparison.OrdinalIgnoreCase)))
        {
            _logger.LogInformation("CLI seed operation finished in Entitlements module. Shutting down host...");
            _lifetime.StopApplication();
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
