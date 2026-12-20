using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.Persistence;
using Entitlements.Application.Abstractions;
using Entitlements.Infrastructure.Persistence;
using Entitlements.Infrastructure.Persistence.Seeding;
using Identity.Application.Abstractions;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace API.Catalog;

/// <summary>
/// Production-safe orchestrator that reconciles all baseline platform catalogs
/// (permissions, super-admin &amp; SCRIPE internal roles, features, editions, workspaces,
/// menus, internal subscription, and production module baselines) without ever
/// executing development data seeders.
/// </summary>
public sealed class EssentialCatalogSyncService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<EssentialCatalogSyncService> _logger;
    private readonly IHostEnvironment _environment;
    private readonly IConfiguration _configuration;

    public EssentialCatalogSyncService(
        IServiceProvider serviceProvider,
        ILogger<EssentialCatalogSyncService> logger,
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
    /// Computes drift before sync, optionally applies production-only catalog reconciliation,
    /// invalidates runtime catalogs, and computes the verified post-sync diff.
    /// </summary>
    public async Task<CatalogSyncReport> SyncAsync(
        bool pruneOrphans = false,
        bool dryRun = false,
        CancellationToken ct = default
    )
    {
        using var scope = _serviceProvider.CreateScope();
        var diffService = scope.ServiceProvider.GetRequiredService<EssentialCatalogDiffService>();
        var before = await diffService.ComputeDiffAsync(ct);

        if (dryRun)
        {
            return new CatalogSyncReport(
                DateTime.UtcNow,
                _environment.EnvironmentName,
                Applied: false,
                DryRun: true,
                PrunedOrphans: pruneOrphans,
                Before: before,
                After: before
            );
        }

        using (SeedingScope.Begin())
        {
            var identityDb = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
            var entitlementsDb = scope.ServiceProvider.GetRequiredService<EntitlementsDbContext>();
            var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
            var permissionProviders = scope
                .ServiceProvider.GetServices<IModulePermissionProvider>()
                .ToList();
            var menuProviders = scope.ServiceProvider.GetServices<IModuleMenuProvider>().ToList();

            var activePermissions =
                permissionProviders.Count > 0
                    ? await PermissionSeeder.SyncFromProvidersAsync(
                        identityDb,
                        permissionProviders,
                        _logger,
                        ct,
                        pruneOrphans
                    )
                    : [];

            await ScripeInternalTenantSeeder.SyncAsync(
                identityDb,
                passwordHasher,
                _configuration,
                _environment,
                _logger,
                ct
            );

            await RoleAndAdminSeeder.SyncAsync(
                identityDb,
                passwordHasher,
                activePermissions,
                _logger,
                ct,
                permissionProviders,
                _configuration,
                _environment
            );

            if (menuProviders.Count > 0)
            {
                await WorkspaceSeeder.SyncAsync(
                    identityDb,
                    menuProviders,
                    _logger,
                    ct,
                    pruneOrphans
                );
                await MenuItemSeeder.SyncFromProvidersAsync(
                    identityDb,
                    menuProviders,
                    _logger,
                    ct,
                    pruneOrphans
                );
            }

            await FeatureSeeder.SeedAsync(scope.ServiceProvider, pruneOrphans, ct);
            await EditionSeeder.SeedAsync(scope.ServiceProvider, pruneOrphans, ct);
            await ScripeInternalSubscriptionSeeder.SeedAsync(scope.ServiceProvider, ct);

            // Run remaining production baseline module seeders (skip EntitlementsStartupSeeder
            // so its explicit pruneOrphans pass above is preserved cleanly).
            var moduleSeeders = scope
                .ServiceProvider.GetServices<IModuleSeeder>()
                .Where(s =>
                    !string.Equals(s.ModuleName, "Entitlements", StringComparison.OrdinalIgnoreCase)
                )
                .OrderBy(s => s.Order)
                .ThenBy(s => s.ModuleName, StringComparer.OrdinalIgnoreCase)
                .ToList();

            foreach (var seeder in moduleSeeders)
            {
                ct.ThrowIfCancellationRequested();
                await seeder.SeedAsync(scope.ServiceProvider, ct);
            }

            identityDb.ChangeTracker.Clear();
            entitlementsDb.ChangeTracker.Clear();

            InvalidateRuntimeCaches(scope.ServiceProvider);
        }

        var postScope = _serviceProvider.CreateScope();
        try
        {
            var postDiffService =
                postScope.ServiceProvider.GetRequiredService<EssentialCatalogDiffService>();
            var after = await postDiffService.ComputeDiffAsync(ct);

            return new CatalogSyncReport(
                DateTime.UtcNow,
                _environment.EnvironmentName,
                Applied: true,
                DryRun: false,
                PrunedOrphans: pruneOrphans,
                Before: before,
                After: after
            );
        }
        finally
        {
            if (postScope is IAsyncDisposable asyncDisposable)
                await asyncDisposable.DisposeAsync();
            else
                postScope.Dispose();
        }
    }

    private static void InvalidateRuntimeCaches(IServiceProvider sp)
    {
        var navInvalidator = sp.GetService<IStaticNavigationCatalogInvalidator>();
        navInvalidator?.InvalidateWorkspaces();
        navInvalidator?.InvalidateMenuItems();
        navInvalidator?.InvalidateTenantActivity();

        var featureCache = sp.GetService<IFeatureCache>();
        if (featureCache is not null)
        {
            var identityDb = sp.GetService<IdentityDbContext>();
            if (identityDb is not null)
            {
                foreach (
                    var tid in identityDb
                        .Tenants.AsNoTracking()
                        .Where(t => !t.IsDeleted)
                        .Select(t => t.Id)
                )
                {
                    featureCache.InvalidateTenant(tid);
                }
            }
        }
    }
}
