using Core.Infrastructure.Architecture;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.Persistence.Seeding;

/// <summary>
/// Active pipeline opportunity and stage-transition history seed helpers for the sovereign
/// <c>SCRIPE</c> internal tenant under <see cref="CRMDevDataSeeder"/>.
/// </summary>
public partial class CRMDevDataSeeder
{
    private static async Task<(
        Guid Opp1Id,
        Guid Opp2Id,
        Guid Opp3Id,
        Guid Opp4Id,
        Guid Opp5WonId,
        Guid Opp6LostId
    )> SeedScripeOpportunitiesAsync(
        CRMDbContext context,
        Guid tenantId,
        Guid userId,
        string currency,
        DateTime utcNow,
        CrmPipeline pipeline,
        Dictionary<string, CrmPipelineStage> stagesByKey,
        ScripeSeededAccountIds accounts,
        Guid leadConvertedId,
        Guid opp1Id,
        CancellationToken ct
    )
    {
        var discovery = stagesByKey["default.discovery"];
        var qualification = stagesByKey["default.qualification"];
        var solutionFit = stagesByKey["default.solution_fit"];
        var proposal = stagesByKey["default.proposal"];
        var negotiation = stagesByKey["default.negotiation"];

        var opp2Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmOpportunity", 2);
        var opp3Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmOpportunity", 3);
        var opp4Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmOpportunity", 4);
        var opp5WonId = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmOpportunity", 5);
        var opp6LostId = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmOpportunity", 6);

        if (!await context.Opportunities.IgnoreQueryFilters().AnyAsync(o => o.Id == opp1Id, ct))
        {
            await context.Opportunities.AddAsync(
                new CrmOpportunity
                {
                    Id = opp1Id,
                    TenantId = tenantId,
                    Title = "Nile Sporting Ventures Multi-Site Venue & CRM Rollout",
                    DealKind = DealKind.NewBusiness,
                    HqOutcomeKind = HqOutcomeKind.NewSaaS,
                    LeadId = leadConvertedId,
                    AccountId = accounts.ClubAccountId,
                    CanonicalContactId = DevSeedConstants.GetScripeDemoClubOrgContactId(tenantId),
                    PipelineId = pipeline.Id,
                    StageId = discovery.Id,
                    StageKey = discovery.StageKey,
                    StageLabelEnSnapshot = discovery.LabelEn,
                    StageLabelArSnapshot = discovery.LabelAr,
                    PipelineVersionSnapshot = 1,
                    Status = OpportunityStatus.Open,
                    EstimatedAmount = 650000m,
                    CurrencyCode = currency,
                    TargetCloseDate = utcNow.AddMonths(2),
                    OwnerUserId = userId,
                    CreatedAt = utcNow.AddDays(-15),
                    ModifiedAt = utcNow.AddDays(-15),
                },
                ct
            );

            await context.OpportunityStageHistory.AddAsync(
                CreateStageHistory(
                    tenantId,
                    opp1Id,
                    pipeline.Id,
                    null,
                    discovery.StageKey,
                    null,
                    discovery.LabelEn,
                    OpportunityStageTransitionKind.Created,
                    userId,
                    utcNow.AddDays(-15),
                    "Created from converted enterprise club lead."
                ),
                ct
            );
        }

        if (!await context.Opportunities.IgnoreQueryFilters().AnyAsync(o => o.Id == opp2Id, ct))
        {
            await context.Opportunities.AddAsync(
                new CrmOpportunity
                {
                    Id = opp2Id,
                    TenantId = tenantId,
                    Title = "Egyptian Padel Federation National Court Network",
                    DealKind = DealKind.NewBusiness,
                    HqOutcomeKind = HqOutcomeKind.NewSaaS,
                    AccountId = accounts.FederationAccountId,
                    CanonicalContactId = DevSeedConstants.GetScripeDemoFederationOrgContactId(tenantId),
                    PipelineId = pipeline.Id,
                    StageId = qualification.Id,
                    StageKey = qualification.StageKey,
                    StageLabelEnSnapshot = qualification.LabelEn,
                    StageLabelArSnapshot = qualification.LabelAr,
                    PipelineVersionSnapshot = 1,
                    Status = OpportunityStatus.Open,
                    EstimatedAmount = 920000m,
                    CurrencyCode = currency,
                    TargetCloseDate = utcNow.AddDays(45),
                    OwnerUserId = DevSeedConstants.GetScripeCrmSalesRepUserId(tenantId),
                    CreatedAt = utcNow.AddDays(-18),
                    ModifiedAt = utcNow.AddDays(-8),
                },
                ct
            );

            await context.OpportunityStageHistory.AddRangeAsync(
                CreateStageHistory(
                    tenantId,
                    opp2Id,
                    pipeline.Id,
                    null,
                    discovery.StageKey,
                    null,
                    discovery.LabelEn,
                    OpportunityStageTransitionKind.Created,
                    DevSeedConstants.GetScripeCrmSalesRepUserId(tenantId),
                    utcNow.AddDays(-18),
                    "Federation expansion deal intake."
                ),
                CreateStageHistory(
                    tenantId,
                    opp2Id,
                    pipeline.Id,
                    discovery.StageKey,
                    qualification.StageKey,
                    discovery.LabelEn,
                    qualification.LabelEn,
                    OpportunityStageTransitionKind.AdjacentForward,
                    DevSeedConstants.GetScripeCrmSalesRepUserId(tenantId),
                    utcNow.AddDays(-8),
                    "Technical requirements verified across 18 venues."
                )
            );
        }

        var existingOpp3 = await context
            .Opportunities.IgnoreQueryFilters()
            .FirstOrDefaultAsync(o => o.Id == opp3Id, ct);
        if (existingOpp3 is null)
        {
            await context.Opportunities.AddAsync(
                new CrmOpportunity
                {
                    Id = opp3Id,
                    TenantId = tenantId,
                    Title = "Pyramids Sports Academy Full-Stack Enterprise License",
                    DealKind = DealKind.NewBusiness,
                    HqOutcomeKind = HqOutcomeKind.NewSaaS,
                    AccountId = accounts.AcademyAccountId,
                    CanonicalContactId = DevSeedConstants.GetScripeDemoAcademyOrgContactId(tenantId),
                    PipelineId = pipeline.Id,
                    StageId = proposal.Id,
                    StageKey = proposal.StageKey,
                    StageLabelEnSnapshot = proposal.LabelEn,
                    StageLabelArSnapshot = proposal.LabelAr,
                    PipelineVersionSnapshot = 1,
                    SolutionFitConfirmed = true,
                    Status = OpportunityStatus.Open,
                    EstimatedAmount = 1250000m,
                    CurrencyCode = currency,
                    TargetCloseDate = utcNow.AddDays(25),
                    OwnerUserId = DevSeedConstants.GetScripeCrmManagerUserId(tenantId),
                    CreatedAt = utcNow.AddDays(-24),
                    ModifiedAt = utcNow.AddDays(-4),
                },
                ct
            );

            await context.OpportunityStageHistory.AddRangeAsync(
                CreateStageHistory(
                    tenantId,
                    opp3Id,
                    pipeline.Id,
                    null,
                    discovery.StageKey,
                    null,
                    discovery.LabelEn,
                    OpportunityStageTransitionKind.Created,
                    DevSeedConstants.GetScripeCrmManagerUserId(tenantId),
                    utcNow.AddDays(-24),
                    "Direct enterprise proposal opportunity."
                ),
                CreateStageHistory(
                    tenantId,
                    opp3Id,
                    pipeline.Id,
                    discovery.StageKey,
                    solutionFit.StageKey,
                    discovery.LabelEn,
                    solutionFit.LabelEn,
                    OpportunityStageTransitionKind.OverrideSkipForward,
                    DevSeedConstants.GetScripeCrmManagerUserId(tenantId),
                    utcNow.AddDays(-12),
                    "Passed Demo Arena architecture sign-off.",
                    usedOverride: true
                ),
                CreateStageHistory(
                    tenantId,
                    opp3Id,
                    pipeline.Id,
                    solutionFit.StageKey,
                    proposal.StageKey,
                    solutionFit.LabelEn,
                    proposal.LabelEn,
                    OpportunityStageTransitionKind.AdjacentForward,
                    DevSeedConstants.GetScripeCrmManagerUserId(tenantId),
                    utcNow.AddDays(-4),
                    "Formal EGP commercial pricing schedule issued."
                )
            );
        }
        else
        {
            HealSeededOpportunityAccountIfNeeded(
                existingOpp3,
                accounts.ClubAccountId,
                DevSeedConstants.GetScripeDemoClubOrgContactId(tenantId),
                accounts.AcademyAccountId,
                DevSeedConstants.GetScripeDemoAcademyOrgContactId(tenantId)
            );
        }

        var existingOpp4 = await context
            .Opportunities.IgnoreQueryFilters()
            .FirstOrDefaultAsync(o => o.Id == opp4Id, ct);
        if (existingOpp4 is null)
        {
            await context.Opportunities.AddAsync(
                new CrmOpportunity
                {
                    Id = opp4Id,
                    TenantId = tenantId,
                    Title = "Red Sea Resorts Racquet & Aquatics OS Annual Contract",
                    DealKind = DealKind.Expansion,
                    AccountId = accounts.ResortAccountId,
                    CanonicalContactId = DevSeedConstants.GetScripeDemoResortOrgContactId(tenantId),
                    PipelineId = pipeline.Id,
                    StageId = negotiation.Id,
                    StageKey = negotiation.StageKey,
                    StageLabelEnSnapshot = negotiation.LabelEn,
                    StageLabelArSnapshot = negotiation.LabelAr,
                    PipelineVersionSnapshot = 1,
                    SolutionFitConfirmed = true,
                    Status = OpportunityStatus.Open,
                    EstimatedAmount = 780000m,
                    CurrencyCode = currency,
                    TargetCloseDate = utcNow.AddDays(12),
                    OwnerUserId = userId,
                    CreatedAt = utcNow.AddDays(-32),
                    ModifiedAt = utcNow.AddDays(-2),
                },
                ct
            );

            await context.OpportunityStageHistory.AddAsync(
                CreateStageHistory(
                    tenantId,
                    opp4Id,
                    pipeline.Id,
                    proposal.StageKey,
                    negotiation.StageKey,
                    proposal.LabelEn,
                    negotiation.LabelEn,
                    OpportunityStageTransitionKind.AdjacentForward,
                    userId,
                    utcNow.AddDays(-2),
                    "MSA redlines under final review."
                ),
                ct
            );
        }
        else
        {
            HealSeededOpportunityAccountIfNeeded(
                existingOpp4,
                accounts.ClubAccountId,
                DevSeedConstants.GetScripeDemoClubOrgContactId(tenantId),
                accounts.ResortAccountId,
                DevSeedConstants.GetScripeDemoResortOrgContactId(tenantId)
            );
        }

        await SeedScripeClosedOpportunitiesAsync(
            context,
            tenantId,
            userId,
            currency,
            utcNow,
            pipeline,
            proposal,
            negotiation,
            accounts,
            opp5WonId,
            opp6LostId,
            ct
        );

        return (opp1Id, opp2Id, opp3Id, opp4Id, opp5WonId, opp6LostId);
    }

    private static void HealSeededOpportunityAccountIfNeeded(
        CrmOpportunity existing,
        Guid legacyAccountId,
        Guid legacyContactId,
        Guid targetAccountId,
        Guid targetContactId
    )
    {
        var updated = false;
        if (existing.AccountId == legacyAccountId)
        {
            existing.AccountId = targetAccountId;
            updated = true;
        }

        if (existing.CanonicalContactId == legacyContactId)
        {
            existing.CanonicalContactId = targetContactId;
            updated = true;
        }

        if (updated)
        {
            existing.AdvanceRowVersion();
        }
    }
}
