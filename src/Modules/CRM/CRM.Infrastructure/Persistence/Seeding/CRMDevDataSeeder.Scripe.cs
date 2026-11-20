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
        ILogger logger,
        CancellationToken ct
    )
    {
        var tenantId = InternalTenantConstants.ScripeTenantId;
        var adminUserId = InternalTenantConstants.ScripeTenantAdminId;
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
            if (
                string.IsNullOrWhiteSpace(scripeSettings.CustomFieldsConfigJson)
                || string.Equals(
                    scripeSettings.CustomFieldsConfigJson,
                    defaultGovernanceJson,
                    StringComparison.Ordinal
                )
            )
            {
                scripeSettings.CustomFieldsConfigJson = BuildScripeDevGovernanceConfigJson();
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

        var (clubAccountId, fedAccountId) = await SeedScripeAccountsAsync(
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
            clubAccountId,
            fedAccountId,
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
            clubAccountId,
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
            clubAccountId,
            fedAccountId,
            leadConvertedId,
            opp1Id,
            ct
        );

        await SeedScripeSalesActivitiesAsync(
            context,
            tenantId,
            adminUserId,
            utcNow,
            clubAccountId,
            leadNewId,
            oppIds,
            ct
        );

        logger.LogInformation(
            "Seeded SCRIPE internal B2B CRM dogfooding dataset in {Currency}",
            currency
        );
    }

    private static string BuildScripeDevGovernanceConfigJson() =>
        """
            {"customFields":[{"id":"cf-scripe-opp-rollout-sites","entityTypeKey":"crm.opportunity","key":"deployment_site_count","labelEn":"Target Deployment Sites","labelAr":"عدد الفروع المستهدفة","valueType":"Number","isRequired":false,"defaultStageGateKey":"default.proposal","createdAtIso":"2026-01-01T00:00:00.000Z"},{"id":"cf-scripe-opp-msa-ref","entityTypeKey":"crm.opportunity","key":"msa_contract_reference","labelEn":"MSA / Legal Reference ID","labelAr":"رقم مرجع الاتفاقية القانونية","valueType":"Text","isRequired":false,"defaultStageGateKey":"default.negotiation","createdAtIso":"2026-01-01T00:00:00.000Z"}],"crmRoles":[{"id":"pipe-role-deal-desk","key":"pipe_role:deal_desk","nameEn":"SCRIPE Deal Desk Approver","nameAr":"معتمد مكتب صفقات سكرايب","descriptionEn":"Reviews EGP pricing tiers, multi-branch discounts, and SLA commitments.","descriptionAr":"يراجع خطط التسعير بالجنيه المصري وخصومات الفروع المتعددة ومستويات الخدمة.","memberNames":["Nourhan Zaki","Karim El-Naggar"],"maxApprovalThresholdAmount":500000,"backupRoleKey":"pipe_role:commercial_director","color":"blue","permissions":["crm.opportunities.read","crm.opportunities.stage","crm.opportunities.stage.override"],"isSystem":true},{"id":"pipe-role-commercial-director","key":"pipe_role:commercial_director","nameEn":"SCRIPE Commercial Director Sign-Off","nameAr":"اعتماد المدير التجاري - سكرايب","descriptionEn":"Executive commercial sign-off for enterprise club rollouts and federation deals.","descriptionAr":"الاعتماد التجاري التنفيذي لعقود الأندية الكبرى والاتحادات الرياضية.","memberNames":["Karim El-Naggar","SCRIPE Admin"],"maxApprovalThresholdAmount":2000000,"backupRoleKey":null,"color":"indigo","permissions":["crm.opportunities.read","crm.opportunities.stage","crm.opportunities.stage.override","crm.opportunities.close","crm.workflow_roles.manage"],"isSystem":true}],"buyingCommitteeRoles":[{"key":"DecisionMaker","labelEn":"Club / Federation Decision Maker","labelAr":"صانع القرار","isSystem":true},{"key":"ExecutiveSponsor","labelEn":"Board / Executive Sponsor","labelAr":"الراعي التنفيذي","isSystem":true},{"key":"TechnicalEvaluator","labelEn":"IT & Ops Evaluator","labelAr":"المقيّم التقني والتشغيلي","isSystem":true}],"configuredLossReasons":[{"code":"TIMING_DEFERRED","labelEn":"Timing / Budget Cycle Deferred","labelAr":"تأجيل التوقيت أو دورة الميزانية"},{"code":"SCOPE_MISMATCH","labelEn":"Scope / Facility Fit Mismatch","labelAr":"عدم ملاءمة النطاق"},{"code":"COMPETITOR","labelEn":"Lost to Competing System","labelAr":"خسارة لصالح نظام منافس"},{"code":"PRICING","labelEn":"Commercial Terms / Pricing","labelAr":"التسعير أو الشروط التجارية"}],"configuredActivityTypes":[{"code":"Note","labelEn":"Note","labelAr":"ملاحظة"},{"code":"CallLog","labelEn":"Call Log","labelAr":"سجل مكالمة"},{"code":"MeetingLog","labelEn":"Demo / Meeting Log","labelAr":"سجل عرض أو اجتماع"}]}
            """;
}
