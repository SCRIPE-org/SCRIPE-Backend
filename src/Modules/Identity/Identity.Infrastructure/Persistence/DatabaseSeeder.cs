using Core.Application.Abstractions.Seeding;
using Identity.Application.Abstractions;
using Identity.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence;

/// <summary>
/// Database seeder orchestrator — runs on application startup.
///
/// Seeding strategy (updated — provider-based architecture):
///   1. Guardian Triggers    → always idempotent (CREATE OR REPLACE)
///   2. Permissions          → SMART SYNC via IModulePermissionProvider (all modules)
///   3. Roles + Super Admin  → SMART RECOVERY (re-create if deleted, fix missing assignments)
///   4. Workspaces           → SMART SYNC via IModuleMenuProvider (workspace metadata)
///   5. Menu Items           → SMART SYNC via IModuleMenuProvider (upsert by Slug)
///   6. Message Templates    → SEED ONCE (only if table is empty)
///   7. Login Themes         → SEED ONCE (only if table is empty)
///   8. Dashboard Presets    → SEED ONCE (only if table is empty)
///
/// Module providers (IModulePermissionProvider, IModuleMenuProvider) are
/// auto-discovered from DI — each module registers its own in DependencyInjection.cs.
/// The CLI (scripe new-module) generates a provider class for each new module.
/// </summary>
public class DatabaseSeeder : IHostedService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<DatabaseSeeder> _logger;
    private readonly IHostEnvironment _environment;
    private readonly IConfiguration _configuration;

    public DatabaseSeeder(
        IServiceProvider serviceProvider,
        ILogger<DatabaseSeeder> logger,
        IHostEnvironment environment,
        IConfiguration configuration
    )
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
        _environment = environment;
        _configuration = configuration;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        using var scope = _serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();

        // Resolve all registered module providers from DI
        var permissionProviders = scope.ServiceProvider
            .GetServices<IModulePermissionProvider>()
            .ToList();

        var menuProviders = scope.ServiceProvider
            .GetServices<IModuleMenuProvider>()
            .ToList();

        // Apply pending migrations
        await context.Database.MigrateAsync(cancellationToken);

        var isSeedingEnabled = _configuration.GetValue<bool>("SeedDatabase:Enabled", true)
            || System.Array.Exists(System.Environment.GetCommandLineArgs(), arg => arg.Equals("--seed", System.StringComparison.OrdinalIgnoreCase));
        if (!isSeedingEnabled)
        {
            _logger.LogInformation("Database seeding is disabled in configuration. Skipping data seed.");
            return;
        }

        _logger.LogInformation(
            "Starting database seeding... ({PermissionProviders} permission providers, {MenuProviders} menu providers)",
            permissionProviders.Count,
            menuProviders.Count
        );

        // ── 1. Guardian triggers (idempotent — CREATE OR REPLACE) ──────────
        await GuardianTriggerSeeder.EnsureAsync(context, _logger, cancellationToken);

        // ── 2. Permissions — provider-based smart sync ──────────────────────
        List<Identity.Domain.Entities.Permission> allPermissions = new();
        if (permissionProviders.Count > 0)
        {
            allPermissions = await PermissionSeeder.SyncFromProvidersAsync(
                context,
                permissionProviders,
                _logger,
                cancellationToken
            );
        }

        // ── 3. Roles + Super Admin — smart recovery ─────────────────────────
        await RoleAndAdminSeeder.SyncAsync(
            context,
            passwordHasher,
            allPermissions,
            _logger,
            cancellationToken
        );

        // ── 4. Workspaces — provider-based smart sync ───────────────────────
        //    New workspaces declared by providers are inserted; existing system
        //    workspaces get their metadata updated; custom workspaces are preserved.
        if (menuProviders.Count > 0)
        {
            await WorkspaceSeeder.SyncAsync(context, menuProviders, _logger, cancellationToken);

            // ── 5. Menu Items — provider-based smart sync ───────────────────
            //    Runs AFTER WorkspaceSeeder so WorkspaceIds can be resolved.
            //    Upserts by Slug; preserves custom (IsSystem=false) items.
            await MenuItemSeeder.SyncFromProvidersAsync(
                context,
                menuProviders,
                _logger,
                cancellationToken
            );
        }
        else
        {
            // No providers registered — menu items will not be seeded.
            // Register at least one IModuleMenuProvider to populate the menu.
            _logger.LogWarning("No IModuleMenuProvider registrations found. Menu items will not be seeded.");
        }

        // ── 6. Message Templates — seed once ────────────────────────────────
        //    Logo URL is baked from the configured frontend base URL so seeded
        //    emails render the SCRIPE logo (served at {FrontendBaseUrl}/app-logo.png).
        var tenancySettings = scope
            .ServiceProvider.GetRequiredService<
                Microsoft.Extensions.Options.IOptions<Core.Application.Settings.TenancySettings>
            >()
            .Value;
        var emailLogoUrl = Core.Application.Emails.ScripeEmailTheme.LogoUrl(
            tenancySettings.FrontendBaseUrl
        );
        await MessageTemplateSeeder.SeedIfEmptyAsync(
            context,
            _logger,
            cancellationToken,
            emailLogoUrl
        );

        // ── 7. Login Themes — seed once ─────────────────────────────────────
        await LoginThemeSeeder.SeedIfEmptyAsync(context, _logger, cancellationToken);

        // ── 8. Dashboard Presets — seed once ────────────────────────────────
        await DashboardPresetSeeder.SeedIfEmptyAsync(context, _logger, cancellationToken);

        // Dev-only seeder — DISABLED (uncomment to seed massive dev data)
        // if (_environment.IsDevelopment())
        // {
        //     _logger.LogInformation("Development environment detected — running DevSeeder...");
        //     await DevSeeder.SeedAsync(
        //         context, passwordHasher, allPermissions, _logger, cancellationToken
        //     );
        // }

        _logger.LogInformation("Database seeding complete");
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
