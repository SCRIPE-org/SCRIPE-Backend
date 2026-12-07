using Core.Application.Abstractions;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.Database;
using CustomFields.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CustomFields.Infrastructure.Persistence;

/// <summary>
/// CustomFields module seeder — registered via DI, invoked by <c>DatabaseSeeder</c>.
/// Applies migrations, reconciles platform option sets, and backfills tenant encryption keys
/// across all tenants in bounded paginated batches.
/// </summary>
public class CustomFieldsModuleSeeder : IModuleSeeder
{
    private const int TenantBackfillPageSize = 200;

    public string ModuleName => "CustomFields";
    public int Order => 100;

    public async Task SeedAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("CustomFieldsSeeder");

        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<CustomFieldsDbContext>();

        if (context.Database.IsRelational())
        {
            logger.LogInformation("Applying pending CustomFields migrations...");
            await MigratorDbContextFactory.EnsureSchemaAndMigrateAsync(
                scope.ServiceProvider,
                context,
                ct
            );
        }

        var clock = scope.ServiceProvider.GetService<IDateTimeProvider>();
        await PlatformOptionSetSeeder.SeedAsync(
            context,
            clock?.UtcNow ?? DateTime.UtcNow,
            logger,
            ct
        );

        // Backfill cryptographic keys for all existing tenants in bounded batches
        var provisioner = scope.ServiceProvider.GetService<ITenantCryptographicProvisioner>();
        var tenantResolver = scope.ServiceProvider.GetService<ITenantInfoResolver>();
        if (provisioner != null && tenantResolver != null)
        {
            var page = 1;
            var processed = 0;

            while (true)
            {
                ct.ThrowIfCancellationRequested();

                var (tenants, totalCount) = await tenantResolver.GetPagedAsync(
                    page,
                    TenantBackfillPageSize,
                    ct
                );

                if (tenants.Count == 0)
                {
                    break;
                }

                var pageTenantIds = tenants.Select(t => t.Id).ToList();
                var existingKeyTenantIds = (
                    await context
                        .CustomFieldTenantEncryptionKeys.IgnoreQueryFilters()
                        .Where(k => k.TenantId.HasValue && pageTenantIds.Contains(k.TenantId.Value))
                        .Select(k => k.TenantId!.Value)
                        .ToListAsync(ct)
                ).ToHashSet();

                foreach (var tenant in tenants)
                {
                    if (!existingKeyTenantIds.Contains(tenant.Id))
                    {
                        logger.LogInformation(
                            "Auto-provisioning missing encryption key for tenant {TenantCode} ({TenantId})...",
                            tenant.Code,
                            tenant.Id
                        );
                        var provisionResult = await provisioner.ProvisionTenantKeyAsync(
                            tenant.Id,
                            tenant.Code,
                            ct
                        );
                        if (provisionResult.IsFailure)
                        {
                            throw new InvalidOperationException(
                                $"Failed to provision encryption key for tenant {tenant.Code} ({tenant.Id}): {provisionResult.Error.Message}"
                            );
                        }
                    }

                    processed++;
                }

                context.ChangeTracker.Clear();

                if (processed >= totalCount || tenants.Count < TenantBackfillPageSize)
                {
                    break;
                }

                page++;
            }
        }

        logger.LogInformation("CustomFields seeding complete ✅");
    }
}
