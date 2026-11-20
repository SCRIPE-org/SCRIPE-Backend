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
/// with complete audit-compliant stage transition history.
/// </summary>
public partial class CRMDevDataSeeder : IModuleDevDataSeeder
{
    public string ModuleName => "CRM";
    public int Order => 85;

    public async Task SeedDevAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("CRMDevDataSeeder");
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<CRMDbContext>();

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

        await context.SaveChangesAsync(ct);
        logger.LogInformation("CRM development seeding complete ✅");
    }
}
