using Core.Application.Abstractions.Seeding;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.Persistence;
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
public partial class DatabaseSeeder : IHostedService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<DatabaseSeeder> _logger;
    private readonly IHostEnvironment _environment;
    private readonly IConfiguration _configuration;
    private readonly IHostApplicationLifetime _lifetime;

    /// <summary>
    /// Initializes a new instance of the <see cref="DatabaseSeeder"/> class.
    /// </summary>
    /// <param name="serviceProvider">The root service provider used to create seeding scopes.</param>
    /// <param name="logger">The logger instance.</param>
    /// <param name="environment">The hosting environment.</param>
    /// <param name="configuration">The application configuration.</param>
    /// <param name="lifetime">The application lifetime controller.</param>
    public DatabaseSeeder(
        IServiceProvider serviceProvider,
        ILogger<DatabaseSeeder> logger,
        IHostEnvironment environment,
        IConfiguration configuration,
        IHostApplicationLifetime lifetime
    )
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
        _environment = environment;
        _configuration = configuration;
        _lifetime = lifetime;
    }

    /// <summary>
    /// Executes schema setup, database migrations, and platform/module seeding on host startup.
    /// </summary>
    /// <param name="cancellationToken">A cancellation token triggered when host startup is aborted.</param>
    /// <returns>A task representing the asynchronous startup seeding operation.</returns>
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        using (SeedingScope.Begin())
        {
            using var scope = _serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
            var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();

            // Resolve all registered module providers from DI
            var permissionProviders = scope
                .ServiceProvider.GetServices<IModulePermissionProvider>()
                .ToList();

            var menuProviders = scope.ServiceProvider.GetServices<IModuleMenuProvider>().ToList();

            // Ensure dedicated schema exists before applying migrations
            await context.EnsureSchemaCreatedAsync(cancellationToken);

            // Apply pending migrations safely
            try
            {
                await context.Database.MigrateAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Warning: Automatic migration application encountered an error. Continuing with database seeding..."
                );
            }

            var args = System.Environment.GetCommandLineArgs();
            var isCliSeedMode = System.Array.Exists(
                args,
                arg => arg.StartsWith("--seed", System.StringComparison.OrdinalIgnoreCase)
            );

            var isSeedingEnabled =
                _configuration.GetValue<bool>("SeedDatabase:Enabled", true) || isCliSeedMode;

            if (!isSeedingEnabled)
            {
                _logger.LogInformation(
                    "Database seeding is disabled in configuration. Skipping data seed."
                );
                if (isCliSeedMode)
                {
                    _lifetime.StopApplication();
                }
                return;
            }

            _logger.LogInformation(
                "Starting database seeding... ({PermissionProviders} permission providers, {MenuProviders} menu providers)",
                permissionProviders.Count,
                menuProviders.Count
            );

            // ── 0. Outbox & Inbox Tables — ensure exist across all module schemas ──
            var outboxInitializer =
                scope.ServiceProvider.GetService<Core.Infrastructure.Outbox.OutboxTableInitializer>();
            if (outboxInitializer != null)
            {
                await outboxInitializer.EnsureAllTablesAsync(cancellationToken);
            }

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
                cancellationToken,
                permissionProviders,
                _configuration,
                _environment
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
                _logger.LogWarning(
                    "No IModuleMenuProvider registrations found. Menu items will not be seeded."
                );
            }

            // ── 7. Login Themes — seed once ─────────────────────────────────────
            await LoginThemeSeeder.SeedIfEmptyAsync(context, _logger, cancellationToken);

            // ── 8. Dashboard Presets — seed once ────────────────────────────────
            await DashboardPresetSeeder.SeedIfEmptyAsync(context, _logger, cancellationToken);

            // ── 9. Module Seeders — discover and run all registered IModuleSeeder instances ──────
            await RunModuleSeedersAsync(scope.ServiceProvider, cancellationToken);

            // ── 10. Development Data Seeders (Opt-in only) ───────────────────────
            await RunDevSeedersIfRequestedAsync(scope.ServiceProvider, args, cancellationToken);

            _logger.LogInformation("Database seeding complete");

            if (isCliSeedMode)
            {
                _logger.LogInformation("CLI seed operation finished.");
            }
        }
    }

    /// <summary>
    /// Stops the hosted database seeder service.
    /// </summary>
    /// <param name="cancellationToken">A cancellation token triggered when host shutdown occurs.</param>
    /// <returns>A completed task.</returns>
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
