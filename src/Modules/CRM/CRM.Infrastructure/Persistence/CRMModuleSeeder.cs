using Core.Application.Abstractions;
using Core.Application.Helpers;
using Core.Domain.ReferenceData;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.Database;
using CRM.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CRM.Infrastructure.Persistence;

/// <summary>
/// CRM module seeder — registered via DI, invoked by <c>DatabaseSeeder</c>.
/// Applies pending CRM migrations and idempotently seeds the default commercial pipeline,
/// canonical workflow catalog, and country-aware tenant CRM settings for all provisioned tenants via paginated batches.
/// </summary>
public class CRMModuleSeeder : IModuleSeeder
{
    private const int TenantBackfillPageSize = 200;

    /// <summary>Module name identifier ("CRM").</summary>
    public string ModuleName => "CRM";

    /// <summary>Seeding execution order.</summary>
    public int Order => 100;

    /// <summary>
    /// Executes idempotent baseline migration and default commercial pipeline + currency-aware settings seeding.
    /// </summary>
    /// <param name="serviceProvider">Root application service provider.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task representing the asynchronous module seeding operation.</returns>
    public async Task SeedAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("CRMSeeder");

        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<CRMDbContext>();

        if (context.Database.IsRelational())
        {
            logger.LogInformation("Applying pending CRM migrations...");
            await MigratorDbContextFactory.EnsureSchemaAndMigrateAsync(
                scope.ServiceProvider,
                context,
                ct
            );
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
                var currencyByTenant = tenants
                    .GroupBy(t => t.Id)
                    .ToDictionary(g => g.Key, g => ResolveDefaultCurrency(g.First()));
                var internalTenantIds = tenants
                    .Where(t => t.IsInternal)
                    .Select(t => t.Id)
                    .ToHashSet();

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
                    currencyByTenant,
                    internalTenantIds,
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
    /// Resolves the default ISO 4217 currency code for a tenant using <see cref="CountryCurrencyMap"/>
    /// when <see cref="TenantBasicInfo.CountryCode"/> is set, <c>EGP</c> for internal <c>SCRIPE</c>,
    /// and <c>SAR</c> fallback for commercial tenants without a country code.
    /// </summary>
    /// <param name="tenant">Basic tenant metadata from Identity.</param>
    /// <returns>An uppercase ISO 4217 currency code.</returns>
    internal static string ResolveDefaultCurrency(TenantBasicInfo tenant)
    {
        if (!string.IsNullOrWhiteSpace(tenant.CountryCode))
        {
            return CountryCurrencyMap.Resolve(tenant.CountryCode.Trim()).ToString();
        }

        return
            tenant.IsInternal
            || string.Equals(
                tenant.Code,
                InternalTenantConstants.ScripeTenantCode,
                StringComparison.OrdinalIgnoreCase
            )
            ? InternalTenantConstants.ScripeCurrencyCode
            : "SAR";
    }

    /// <summary>
    /// Idempotently seeds default <see cref="CRM.Domain.Entities.CrmTenantSettings"/> for a tenant.
    /// </summary>
    /// <param name="context">The CRM database context.</param>
    /// <param name="logger">Optional diagnostic logger.</param>
    /// <param name="tenantId">Target tenant identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task representing the asynchronous seeding operation.</returns>
    public static Task SeedDefaultTenantSettingsAsync(
        CRMDbContext context,
        ILogger? logger,
        Guid tenantId,
        CancellationToken ct = default
    ) => CrmSettingsSeeder.SeedDefaultTenantSettingsAsync(context, logger, tenantId, ct);

    /// <summary>
    /// Idempotently ensures the default commercial pipeline and canonical workflow catalog exist for a tenant.
    /// </summary>
    /// <param name="context">The CRM database context.</param>
    /// <param name="logger">Optional diagnostic logger.</param>
    /// <param name="tenantId">Target tenant identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task representing the asynchronous pipeline seeding operation.</returns>
    public static Task SeedDefaultPipelineAsync(
        CRMDbContext context,
        ILogger? logger,
        Guid tenantId,
        CancellationToken ct = default
    ) => CrmPipelineSeeder.SeedDefaultPipelinesAsync(context, logger, tenantId, ct);
}
