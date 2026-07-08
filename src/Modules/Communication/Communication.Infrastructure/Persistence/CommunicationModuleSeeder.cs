using Core.Infrastructure.Architecture;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Communication.Infrastructure.Persistence;

/// <summary>
/// Communication module seeder — registered as IModuleSeeder for CLI discovery,
/// and IHostedService so it runs automatically during application startup.
/// </summary>
public class CommunicationModuleSeeder : IModuleSeeder, IHostedService
{
    private readonly IServiceProvider _serviceProvider;

    public CommunicationModuleSeeder(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
    }

    public string ModuleName => "Communication";
    public int Order => 100; // Runs after Identity (0) and Entitlements (10)

    public async Task SeedAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("CommunicationSeeder");

        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<CommunicationDbContext>();

        logger.LogInformation("Applying pending Communication migrations...");
        await context.Database.MigrateAsync(ct);

        // Seed message templates using Scripe brand theme settings
        var tenancySettings = scope.ServiceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<Core.Application.Settings.TenancySettings>>().Value;
        var emailLogoUrl = Core.Application.Emails.ScripeEmailTheme.LogoUrl(tenancySettings.FrontendBaseUrl);
        await Seeding.MessageTemplateSeeder.SeedIfEmptyAsync(context, logger, ct, emailLogoUrl);

        logger.LogInformation("Communication seeding complete ✅");
    }

    public Task SeedDevAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        return SeedAsync(serviceProvider, ct);
    }

    // ─── IHostedService Implementation ───
    public Task StartAsync(CancellationToken cancellationToken) => SeedAsync(_serviceProvider, cancellationToken);
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
