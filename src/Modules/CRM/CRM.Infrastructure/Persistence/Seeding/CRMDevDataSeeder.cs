using Core.Application.Abstractions;
using Core.Domain.ReferenceData;
using Core.Infrastructure.Architecture;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Infrastructure;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CRM.Infrastructure.Persistence.Seeding;

/// <summary>
/// Development data seeder for CRM module.
/// Seeds rich, realistic leads across all 5 statuses (New, Working, Qualified, Converted, Disqualified),
/// linked PartyKernel projections (AccountPartyRef, ContactPartyRef, PartyCorrelations),
/// and commercial opportunities across all 5 active stages plus terminal Won and Lost deals
/// with complete audit-compliant stage transition history, including internal SCRIPE dogfooding data in EGP.
/// </summary>
public partial class CRMDevDataSeeder : IModuleDevDataSeeder
{
    /// <summary>Gets the owning module name for this development data seeder.</summary>
    public string ModuleName => "CRM";

    /// <summary>Gets the deterministic execution order for this development data seeder.</summary>
    public int Order => 85;

    /// <summary>
    /// Seeds deterministic multi-tenant CRM development data and SCRIPE internal B2B EGP sales dogfooding data.
    /// </summary>
    /// <param name="serviceProvider">The root application service provider.</param>
    /// <param name="ct">A cancellation token.</param>
    /// <returns>A task representing the asynchronous development seeding operation.</returns>
    public async Task SeedDevAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("CRMDevDataSeeder");
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<CRMDbContext>();
        var tenantResolver = scope.ServiceProvider.GetService<ITenantInfoResolver>();
        var adminEmailResolver = scope.ServiceProvider.GetService<ITenantAdminEmailResolver>();

        logger.LogInformation("🌱 Seeding CRM development test data...");

        foreach (var tenantId in DevSeedConstants.AllTenantIds)
        {
            await CrmPipelineSeeder.SeedDefaultPipelinesAsync(context, logger, tenantId, ct);
            await CrmSettingsSeeder.SeedDefaultTenantSettingsAsync(context, logger, tenantId, ct);
        }

        await SeedAhlyCrmDataAsync(context, logger, ct);
        await SeedCityCrmDataAsync(context, logger, ct);
        await SeedFalconCrmDataAsync(context, logger, ct);
        await SeedApexCrmDataAsync(context, logger, ct);
        await SeedCommunityCrmDataAsync(context, logger, ct);
        await SeedArabContractorsCrmDataAsync(context, logger, ct);

        var scripeTenant = tenantResolver is not null
            ? await tenantResolver.GetByCodeAsync(InternalTenantConstants.ScripeTenantCode, ct)
            : null;
        if (scripeTenant is not null)
        {
            var adminContact = adminEmailResolver is not null
                ? await adminEmailResolver.ResolveAsync(scripeTenant.Id, ct)
                : null;
            var scripeAdminId =
                adminContact?.AdminId
                ?? DevSeedConstants.CreateDeterministicGuid(scripeTenant.Id, "ScripeCrmOwner", 1);

            await SeedScripeCrmDataAsync(context, scripeTenant.Id, scripeAdminId, logger, ct);
        }
        else
        {
            logger.LogInformation(
                "Skipping SCRIPE CRM dogfooding dev data: internal tenant not resolved."
            );
        }

        await context.SaveChangesAsync(ct);
        logger.LogInformation("CRM development seeding complete ✅");
    }
}
