using Core.Application.Abstractions;
using Core.Infrastructure.Architecture;
using CRM.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CRM.Infrastructure.Persistence;

/// <summary>
/// CRM module seeder — registered via DI, invoked by <c>DatabaseSeeder</c>.
/// Applies pending CRM migrations and idempotently seeds the default commercial pipeline,
/// canonical workflow catalog, and tenant settings for all provisioned tenants via paginated batches.
/// </summary>
public class CRMModuleSeeder : IModuleSeeder
{
    private const int TenantBackfillPageSize = 200;

    /// <summary>Module name identifier ("CRM").</summary>
    public string ModuleName => "CRM";

    /// <summary>Seeding execution order.</summary>
    public int Order => 100;

    /// <summary>
    /// Executes idempotent baseline migration and default commercial pipeline + settings seeding.
    /// </summary>
    public async Task SeedAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("CRMSeeder");

        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<CRMDbContext>();

        if (context.Database.IsRelational())
        {
            logger.LogInformation("Applying pending CRM migrations...");
            await context.Database.MigrateAsync(ct);
        }

        var tenantResolver = scope.ServiceProvider.GetService<ITenantInfoResolver>();
        if (tenantResolver != null)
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

                var tenantIds = tenants.Select(t => t.Id).ToList();
                await CrmPipelineSeeder.SeedDefaultPipelinesBatchAsync(
                    context,
                    logger,
                    tenantIds,
                    ct
                );
                await CrmSettingsSeeder.SeedDefaultTenantSettingsBatchAsync(
                    context,
                    logger,
                    tenantIds,
                    ct
                );

                // Clear EF change tracker after each batch to prevent O(N^2) DetectChanges
                // and unbounded memory growth when backfilling > 1,000 tenants.
                context.ChangeTracker.Clear();
                processed += tenants.Count;

                if (processed >= totalCount || tenants.Count < TenantBackfillPageSize)
                {
                    break;
                }

                page++;
            }
        }

        logger.LogInformation("CRM seeding complete ✅");
    }

    /// <summary>
    /// Idempotently seeds default <see cref="CRM.Domain.Entities.CrmTenantSettings"/> for a tenant.
    /// </summary>
    public static Task SeedDefaultTenantSettingsAsync(
        CRMDbContext context,
        ILogger? logger,
        Guid tenantId,
        CancellationToken ct = default
    ) => CrmSettingsSeeder.SeedDefaultTenantSettingsAsync(context, logger, tenantId, ct);

    /// <summary>
    /// Idempotently ensures the default commercial pipeline and canonical workflow catalog exist for a tenant.
    /// </summary>
    public static Task SeedDefaultPipelineAsync(
        CRMDbContext context,
        ILogger? logger,
        Guid tenantId,
        CancellationToken ct = default
    ) => CrmPipelineSeeder.SeedDefaultPipelinesAsync(context, logger, tenantId, ct);
}
