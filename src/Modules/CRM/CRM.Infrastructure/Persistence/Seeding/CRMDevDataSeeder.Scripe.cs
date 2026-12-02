using Core.Domain.ReferenceData;
using Core.Infrastructure.Architecture;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CRM.Infrastructure.Persistence.Seeding;

/// <summary>
/// SCRIPE internal sovereign tenant B2B commercial dogfooding seed orchestrator in <c>EGP</c>
/// for <see cref="CRMDevDataSeeder"/>.
/// </summary>
public partial class CRMDevDataSeeder
{
    private static async Task SeedScripeCrmDataAsync(
        CRMDbContext context,
        Guid tenantId,
        Guid adminUserId,
        ILogger logger,
        CancellationToken ct
    )
    {
        var currency = InternalTenantConstants.ScripeCurrencyCode;
        var utcNow = DateTime.UtcNow;

        await CrmPipelineSeeder.SeedDefaultPipelinesAsync(context, logger, tenantId, ct);
        await CrmSettingsSeeder.SeedDefaultTenantSettingsAsync(
            context,
            logger,
            tenantId,
            currency,
            ct
        );

        var scripeSettings = await context
            .TenantSettings.IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.TenantId == tenantId && !s.IsDeleted, ct);
        if (scripeSettings is not null)
        {
            var defaultGovernanceJson = CrmPipelineSeedCatalog.BuildDefaultGovernanceConfigJson();
            var targetGovernanceJson = BuildScripeDevGovernanceConfigJson();
            if (
                ShouldUpgradeScripeGovernanceConfig(
                    scripeSettings.CustomFieldsConfigJson,
                    defaultGovernanceJson
                )
                && !string.Equals(
                    scripeSettings.CustomFieldsConfigJson,
                    targetGovernanceJson,
                    StringComparison.Ordinal
                )
            )
            {
                scripeSettings.CustomFieldsConfigJson = targetGovernanceJson;
                scripeSettings.AdvanceRowVersion();
            }

            scripeSettings.BaseCurrencyCode = currency;
            scripeSettings.DefaultDealCurrencyCode = currency;
        }

        var pipeline = await context
            .Pipelines.IgnoreQueryFilters()
            .Include(p => p.Stages)
            .FirstOrDefaultAsync(p => p.TenantId == tenantId && p.Key == "default", ct);

        if (pipeline == null || pipeline.Stages.Count == 0)
        {
            logger.LogWarning(
                "Default pipeline for SCRIPE internal tenant ({TenantId}) not found, skipping CRM dogfooding seed.",
                tenantId
            );
            return;
        }

        var stagesByKey = pipeline.Stages.ToDictionary(s => s.StageKey);

        var accounts = await SeedScripeAccountsAsync(
            context,
            tenantId,
            adminUserId,
            currency,
            utcNow,
            ct
        );
        var (directorContactId, opsLeadContactId) = await SeedScripeContactsAsync(
            context,
            tenantId,
            adminUserId,
            accounts.ClubAccountId,
            accounts.FederationAccountId,
            utcNow,
            ct
        );

        var leadNewId = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmLead", 1);
        var leadConvertedId = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmLead", 4);
        var opp1Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmOpportunity", 1);

        await SeedScripeLeadsAsync(
            context,
            tenantId,
            adminUserId,
            currency,
            utcNow,
            accounts.ClubAccountId,
            directorContactId,
            leadNewId,
            leadConvertedId,
            opp1Id,
            ct
        );

        var oppIds = await SeedScripeOpportunitiesAsync(
            context,
            tenantId,
            adminUserId,
            currency,
            utcNow,
            pipeline,
            stagesByKey,
            accounts,
            leadConvertedId,
            opp1Id,
            ct
        );

        await SeedScripeSalesActivitiesAsync(
            context,
            tenantId,
            adminUserId,
            utcNow,
            accounts,
            leadNewId,
            oppIds,
            ct
        );

        logger.LogInformation(
            "Seeded SCRIPE internal B2B CRM dogfooding dataset in {Currency}",
            currency
        );
    }
}
