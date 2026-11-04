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
        if (ct.IsCancellationRequested) return;

        var logger = serviceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("CommunicationSeeder");

        try
        {
            using var scope = serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<CommunicationDbContext>();

            logger.LogInformation("Applying pending Communication migrations...");
            await context.Database.MigrateAsync(ct);

            // Seed message templates using Scripe brand theme settings
            var tenancySettings = scope.ServiceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<Core.Application.Settings.TenancySettings>>().Value;
            var emailLogoUrl = Core.Application.Emails.ScripeEmailTheme.LogoUrl(tenancySettings.FrontendBaseUrl);
            await Seeding.MessageTemplateSeeder.SyncAsync(context, logger, ct, emailLogoUrl);

            logger.LogInformation("Communication seeding complete ✅");
        }
        catch (OperationCanceledException)
        {
            logger.LogWarning("Communication seeding operation was canceled due to host shutdown.");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Communication seeding encountered non-fatal error: {Message}", ex.Message);
        }
    }

    public async Task SeedDevAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        await SeedAsync(serviceProvider, ct);
        var devSeeder = serviceProvider.GetServices<IModuleDevDataSeeder>()
            .FirstOrDefault(s => s.ModuleName.Equals(ModuleName, StringComparison.OrdinalIgnoreCase));
        if (devSeeder != null)
        {
            await devSeeder.SeedDevAsync(serviceProvider, ct);
        }
    }

    // ─── IHostedService Implementation ───
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var isCliSeedMode = System.Array.Exists(
            System.Environment.GetCommandLineArgs(),
            arg => arg.StartsWith("--seed", System.StringComparison.OrdinalIgnoreCase)
        );

        // In CLI seed mode, DatabaseSeeder orchestrates calling IModuleSeeder.SeedAsync
        if (!isCliSeedMode)
        {
            await SeedAsync(_serviceProvider, cancellationToken);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
