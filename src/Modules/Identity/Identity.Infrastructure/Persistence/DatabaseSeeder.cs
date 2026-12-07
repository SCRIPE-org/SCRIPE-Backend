using Core.Application.Abstractions.Seeding;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.Database;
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
/// Master database seeder orchestrator — runs on application startup or CLI <c>--seed</c>.
///
/// Seeding strategy (provider-based architecture):
///   1. Guardian Triggers    → always idempotent (CREATE OR REPLACE)
///   2. Permissions          → SMART SYNC via IModulePermissionProvider (all modules)
///   3. Roles + Super Admin  → SMART RECOVERY (re-create if deleted, fix missing assignments)
///   4. Workspaces           → SMART SYNC via IModuleMenuProvider (workspace metadata)
///   5. Menu Items           → SMART SYNC via IModuleMenuProvider (upsert by Slug)
///   6. Login Themes         → SEED ONCE (only if table is empty)
///   7. Dashboard Presets    → SEED ONCE (only if table is empty)
///   8. Module Seeders       → Ordered execution of all registered IModuleSeeder instances
///   9. Dev Data Seeders     → Opt-in only via DevDataSeederRunner in authorized non-production environments
/// </summary>
public partial class DatabaseSeeder : IHostedService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<DatabaseSeeder> _logger;
    private readonly IHostEnvironment _environment;
    private readonly IConfiguration _configuration;

    /// <summary>
    /// Initializes a new instance of the <see cref="DatabaseSeeder"/> class.
    /// </summary>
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

    /// <summary>
    /// Executes schema setup, database migrations, and platform/module seeding on host startup.
    /// </summary>
    public Task StartAsync(CancellationToken cancellationToken) =>
        ExecuteAsync(Environment.GetCommandLineArgs(), cancellationToken);

    /// <summary>
    /// Executes seeding using explicit CLI arguments (testable entry point).
    /// </summary>
    public async Task ExecuteAsync(string[] args, CancellationToken cancellationToken = default)
    {
        // Always fail closed if forbidden dev/reset flags are present in Production or invalid environments,
        // even when SeedDatabase:Enabled is false.
        SeedingEnvironmentGuard.EnsureNoForbiddenFlagsInProduction(
            _environment,
            _configuration,
            args
        );

        var isCliSeedMode = Array.Exists(args, arg =>
            arg.StartsWith("--seed", StringComparison.OrdinalIgnoreCase)
        );

        var isSeedingEnabled =
            _configuration.GetValue<bool>("SeedDatabase:Enabled", true) || isCliSeedMode;

        if (!isSeedingEnabled)
        {
            _logger.LogInformation(
                "Database seeding is disabled in configuration. Skipping migrations and data seed."
            );
            return;
        }

        var isDevSeedRequested = IsDevSeedRequested(args);
        var targetModule = ResolveTargetModule(args);

        using (SeedingScope.Begin())
        {
            using var scope = _serviceProvider.CreateScope();

            ValidateTargetModule(scope.ServiceProvider, targetModule, isDevSeedRequested);

            var shouldRunIdentityCore =
                string.IsNullOrWhiteSpace(targetModule)
                || targetModule.Equals("Identity", StringComparison.OrdinalIgnoreCase);

            if (shouldRunIdentityCore)
            {
                await RunIdentityCoreSeedingAsync(scope.ServiceProvider, cancellationToken);
            }
            else
            {
                _logger.LogInformation(
                    "Targeted module seeding requested for '{Module}'. Skipping Identity core seeding.",
                    targetModule
                );
            }

            // ── Module Seeders — discover and run registered IModuleSeeder instances ──
            await RunModuleSeedersAsync(scope.ServiceProvider, targetModule, cancellationToken);

            // ── Development Data Seeders (Opt-in only, non-production enforced) ──
            await RunDevSeedersIfRequestedAsync(
                scope.ServiceProvider,
                args,
                targetModule,
                cancellationToken
            );

            _logger.LogInformation("Database seeding complete");

            if (isCliSeedMode)
            {
                _logger.LogInformation("CLI seed operation finished.");
            }
        }
    }

    private async Task RunIdentityCoreSeedingAsync(
        IServiceProvider scopedServices,
        CancellationToken cancellationToken
    )
    {
        var coreContext = scopedServices.GetService<CoreDbContext>();
        if (coreContext is not null && coreContext.Database.IsRelational())
        {
            await MigratorDbContextFactory.EnsureSchemaAndMigrateAsync(
                scopedServices,
                coreContext,
                cancellationToken
            );
        }

        var context = scopedServices.GetRequiredService<IdentityDbContext>();
        var passwordHasher = scopedServices.GetRequiredService<IPasswordHasher>();

        var permissionProviders = scopedServices.GetServices<IModulePermissionProvider>().ToList();

        var menuProviders = scopedServices.GetServices<IModuleMenuProvider>().ToList();

        if (context.Database.IsRelational())
        {
            await using var identityMigrator = MigratorDbContextFactory.CreateForMigration(
                scopedServices,
                context,
                out var hasDedicatedMigrationConnection
            );
            var migrationTarget = identityMigrator ?? context;

            try
            {
                // Ensure dedicated schema exists before applying migrations
                await migrationTarget.EnsureSchemaCreatedAsync(cancellationToken);

                // Apply pending migrations — failures MUST propagate so broken schemas never silently continue
                await migrationTarget.Database.MigrateAsync(cancellationToken);

                // ── 1. Guardian triggers (idempotent — CREATE OR REPLACE) ──────────
                await GuardianTriggerSeeder.EnsureAsync(
                    migrationTarget,
                    _logger,
                    cancellationToken
                );
            }
            catch (Exception ex) when (BaseDbContext.IsLeastPrivilegeDdlDenied(ex))
            {
                throw MigratorDbContextFactory.CreateActionableMigrationPermissionException(
                    "Identity",
                    hasDedicatedMigrationConnection,
                    ex
                );
            }
        }
        else
        {
            // Non-relational / in-memory tests still invoke GuardianTriggerSeeder no-op path cleanly
            await GuardianTriggerSeeder.EnsureAsync(context, _logger, cancellationToken);
        }

        await IdentityTenantBackfillSeeder.EnsureAsync(context, _logger, cancellationToken);

        _logger.LogInformation(
            "Starting Identity core database seeding... ({PermissionProviders} permission providers, {MenuProviders} menu providers)",
            permissionProviders.Count,
            menuProviders.Count
        );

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

        // ── 3. SCRIPE Internal Tenant + Roles + Super Admin — smart recovery ─
        await ScripeInternalTenantSeeder.SyncAsync(
            context,
            passwordHasher,
            _configuration,
            _environment,
            _logger,
            cancellationToken
        );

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

        // ── 4. Workspaces & Menu Items — provider-based smart sync ──────────
        if (menuProviders.Count > 0)
        {
            await WorkspaceSeeder.SyncAsync(context, menuProviders, _logger, cancellationToken);

            await MenuItemSeeder.SyncFromProvidersAsync(
                context,
                menuProviders,
                _logger,
                cancellationToken
            );
        }
        else
        {
            _logger.LogWarning(
                "No IModuleMenuProvider registrations found. Menu items will not be seeded."
            );
        }

        // ── 5. Login Themes — seed once ─────────────────────────────────────
        await LoginThemeSeeder.SeedIfEmptyAsync(context, _logger, cancellationToken);

        // ── 6. Dashboard Presets — seed once ────────────────────────────────
        await DashboardPresetSeeder.SeedIfEmptyAsync(context, _logger, cancellationToken);
    }

    /// <summary>
    /// Stops the hosted database seeder service.
    /// </summary>
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
