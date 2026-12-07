using Communication.Infrastructure.Persistence.Seeding;
using Core.Application.Settings;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Communication.Infrastructure.Persistence;

/// <summary>
/// Communication module baseline seeder — applies pending migrations and syncs bilingual message templates.
/// Orchestrated exclusively by <c>DatabaseSeeder</c> via <see cref="IModuleSeeder"/>.
/// </summary>
public class CommunicationModuleSeeder : IModuleSeeder
{
    public string ModuleName => "Communication";
    public int Order => 100;

    public async Task SeedAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        var logger = serviceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("CommunicationSeeder");

        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<CommunicationDbContext>();

        if (context.Database.IsRelational())
        {
            logger.LogInformation("Applying pending Communication migrations...");
            await MigratorDbContextFactory.EnsureSchemaAndMigrateAsync(
                scope.ServiceProvider,
                context,
                ct
            );
        }

        // Seed message templates using Scripe brand theme settings
        var tenancySettings = scope
            .ServiceProvider.GetRequiredService<IOptions<TenancySettings>>()
            .Value;
        var emailLogoUrl = ScripeEmailTheme.LogoUrl(tenancySettings.FrontendBaseUrl);
        await MessageTemplateSeeder.SyncAsync(context, logger, ct, emailLogoUrl);

        logger.LogInformation("Communication seeding complete ✅");
    }
}
