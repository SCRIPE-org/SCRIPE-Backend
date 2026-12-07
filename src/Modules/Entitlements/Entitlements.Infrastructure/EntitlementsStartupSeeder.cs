using Core.Infrastructure.Architecture;
using Core.Infrastructure.Database;
using Entitlements.Infrastructure.Persistence;
using Entitlements.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure;

/// <summary>
/// Entitlements module baseline seeder — applies pending migrations and idempotently
/// seeds features, editions, onboarding rules, Connect settings, and signup welcome content.
/// Orchestrated exclusively by <c>DatabaseSeeder</c> via <see cref="IModuleSeeder"/>.
/// </summary>
public class EntitlementsStartupSeeder : IModuleSeeder
{
    private readonly ILogger<EntitlementsStartupSeeder> _logger;

    public EntitlementsStartupSeeder(ILogger<EntitlementsStartupSeeder> logger)
    {
        _logger = logger;
    }

    public string ModuleName => "Entitlements";
    public int Order => 10;

    public async Task SeedAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        using (var scope = serviceProvider.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<EntitlementsDbContext>();
            if (context.Database.IsRelational())
            {
                _logger.LogInformation("Applying pending Entitlements migrations...");
                await MigratorDbContextFactory.EnsureSchemaAndMigrateAsync(
                    scope.ServiceProvider,
                    context,
                    ct
                );
            }

            await EntitlementsTenantBackfillSeeder.EnsureAsync(context, _logger, ct);
        }

        _logger.LogInformation("Entitlements module startup: Seeding features...");
        await FeatureSeeder.SeedAsync(serviceProvider);

        _logger.LogInformation("Entitlements module startup: Seeding default editions...");
        await EditionSeeder.SeedAsync(serviceProvider);

        _logger.LogInformation(
            "Entitlements module startup: Seeding SCRIPE internal subscription..."
        );
        await ScripeInternalSubscriptionSeeder.SeedAsync(serviceProvider, ct);

        _logger.LogInformation("Entitlements module startup: Seeding onboarding questions...");
        await OnboardingQuestionSeeder.SeedAsync(serviceProvider);

        _logger.LogInformation(
            "Entitlements module startup: Seeding onboarding recommendation rules..."
        );
        await OnboardingRecommendationRuleSeeder.SeedAsync(serviceProvider);

        _logger.LogInformation("Entitlements module startup: Seeding Connect platform settings...");
        await ConnectSettingsSeeder.SeedAsync(serviceProvider);

        _logger.LogInformation(
            "Entitlements module startup: Seeding signup welcome + trust content..."
        );
        await SignupWelcomeContentSeeder.SeedAsync(serviceProvider);
        _logger.LogInformation("Entitlements module startup complete ✅");
    }
}
