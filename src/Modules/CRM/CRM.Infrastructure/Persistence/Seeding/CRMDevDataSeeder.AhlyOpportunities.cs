using Core.Infrastructure.Architecture;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.Persistence.Seeding;

/// <summary>
/// Active commercial opportunity seeding helpers (Stages 1..4) for Al-Ahly tenant in <see cref="CRMDevDataSeeder"/>.
/// </summary>
public partial class CRMDevDataSeeder
{
    private static async Task SeedAhlyOpenOpportunitiesAsync(
        CRMDbContext context,
        Guid tenantId,
        Guid adminUserId,
        DateTime utcNow,
        CrmPipeline pipeline,
        Dictionary<string, CrmPipelineStage> stagesByKey,
        Guid account1Id,
        Guid leadConvertedId,
        Guid convertedOppId,
        CancellationToken ct
    )
    {
        var discoveryStage = stagesByKey["default.discovery"];
        var qualificationStage = stagesByKey["default.qualification"];
        var solutionFitStage = stagesByKey["default.solution_fit"];
        var proposalStage = stagesByKey["default.proposal"];

        // Opportunity 1: Active in Discovery (Stage 1)
        var opp1Id = convertedOppId;
        if (!await context.Opportunities.IgnoreQueryFilters().AnyAsync(o => o.Id == opp1Id, ct))
        {
            await context.Opportunities.AddAsync(
                new CrmOpportunity
                {
                    Id = opp1Id,
                    TenantId = tenantId,
                    Title = "ProSport Official Gear Sponsorship 2026/27",
                    DealKind = DealKind.NewBusiness,
                    LeadId = leadConvertedId,
                    AccountId = account1Id,
                    PartyId = DevSeedConstants.VendorProSportPartyId,
                    PipelineId = pipeline.Id,
                    StageId = discoveryStage.Id,
                    StageKey = discoveryStage.StageKey,
                    StageLabelEnSnapshot = discoveryStage.LabelEn,
                    StageLabelArSnapshot = discoveryStage.LabelAr,
                    PipelineVersionSnapshot = 1,
                    Status = OpportunityStatus.Open,
                    EstimatedAmount = 450000m,
                    CurrencyCode = "EGP",
                    TargetCloseDate = utcNow.AddMonths(2),
                    OwnerUserId = adminUserId,
                    CreatedAt = utcNow.AddDays(-14),
                    ModifiedAt = utcNow.AddDays(-14),
                },
                ct
            );

            await context.OpportunityStageHistory.AddAsync(
                CreateStageHistory(
                    tenantId,
                    opp1Id,
                    pipeline.Id,
                    null,
                    discoveryStage.StageKey,
                    null,
                    discoveryStage.LabelEn,
                    OpportunityStageTransitionKind.Created,
                    adminUserId,
                    utcNow.AddDays(-14),
                    "Initial intake upon conversion from Lead."
                ),
                ct
            );
        }

        // Opportunity 2: Active in Qualification (Stage 2) - Owned by Ahly CRM Sales Rep
        var opp2Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmOpportunity", 2);
        var existingOpp2 = await context
            .Opportunities.IgnoreQueryFilters()
            .FirstOrDefaultAsync(o => o.Id == opp2Id, ct);
        if (existingOpp2 != null)
        {
            existingOpp2.OwnerUserId = DevSeedConstants.AhlyCrmSalesRepAdminId;
        }
        else
        {
            await context.Opportunities.AddAsync(
                new CrmOpportunity
                {
                    Id = opp2Id,
                    TenantId = tenantId,
                    Title = "Telecom Egypt Academy Technology Partnership",
                    DealKind = DealKind.NewBusiness,
                    AccountId = account1Id,
                    PartyId = DevSeedConstants.VendorProSportPartyId,
                    PipelineId = pipeline.Id,
                    StageId = qualificationStage.Id,
                    StageKey = qualificationStage.StageKey,
                    StageLabelEnSnapshot = qualificationStage.LabelEn,
                    StageLabelArSnapshot = qualificationStage.LabelAr,
                    PipelineVersionSnapshot = 1,
                    Status = OpportunityStatus.Open,
                    EstimatedAmount = 850000m,
                    CurrencyCode = "EGP",
                    TargetCloseDate = utcNow.AddMonths(1),
                    OwnerUserId = DevSeedConstants.AhlyCrmSalesRepAdminId,
                    CreatedAt = utcNow.AddDays(-18),
                    ModifiedAt = utcNow.AddDays(-10),
                },
                ct
            );

            await context.OpportunityStageHistory.AddRangeAsync(
                CreateStageHistory(
                    tenantId,
                    opp2Id,
                    pipeline.Id,
                    null,
                    discoveryStage.StageKey,
                    null,
                    discoveryStage.LabelEn,
                    OpportunityStageTransitionKind.Created,
                    adminUserId,
                    utcNow.AddDays(-18),
                    "Direct intake."
                ),
                CreateStageHistory(
                    tenantId,
                    opp2Id,
                    pipeline.Id,
                    discoveryStage.StageKey,
                    qualificationStage.StageKey,
                    discoveryStage.LabelEn,
                    qualificationStage.LabelEn,
                    OpportunityStageTransitionKind.AdjacentForward,
                    adminUserId,
                    utcNow.AddDays(-10),
                    "Qualification criteria met."
                )
            );
        }

        // Opportunity 3: Active in Solution Fit (Stage 3)
        var opp3Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmOpportunity", 3);
        if (!await context.Opportunities.IgnoreQueryFilters().AnyAsync(o => o.Id == opp3Id, ct))
        {
            await context.Opportunities.AddAsync(
                new CrmOpportunity
                {
                    Id = opp3Id,
                    TenantId = tenantId,
                    Title = "National Bank Facility Naming Rights",
                    DealKind = DealKind.Renewal,
                    AccountId = account1Id,
                    PartyId = DevSeedConstants.VendorProSportPartyId,
                    PipelineId = pipeline.Id,
                    StageId = solutionFitStage.Id,
                    StageKey = solutionFitStage.StageKey,
                    StageLabelEnSnapshot = solutionFitStage.LabelEn,
                    StageLabelArSnapshot = solutionFitStage.LabelAr,
                    PipelineVersionSnapshot = 1,
                    Status = OpportunityStatus.Open,
                    EstimatedAmount = 1500000m,
                    CurrencyCode = "EGP",
                    TargetCloseDate = utcNow.AddDays(45),
                    OwnerUserId = adminUserId,
                    CreatedAt = utcNow.AddDays(-25),
                    ModifiedAt = utcNow.AddDays(-8),
                },
                ct
            );

            await context.OpportunityStageHistory.AddRangeAsync(
                CreateStageHistory(
                    tenantId,
                    opp3Id,
                    pipeline.Id,
                    null,
                    discoveryStage.StageKey,
                    null,
                    discoveryStage.LabelEn,
                    OpportunityStageTransitionKind.Created,
                    adminUserId,
                    utcNow.AddDays(-25),
                    "Annual contract renewal cycle."
                ),
                CreateStageHistory(
                    tenantId,
                    opp3Id,
                    pipeline.Id,
                    discoveryStage.StageKey,
                    qualificationStage.StageKey,
                    discoveryStage.LabelEn,
                    qualificationStage.LabelEn,
                    OpportunityStageTransitionKind.AdjacentForward,
                    adminUserId,
                    utcNow.AddDays(-15),
                    "Qualification confirmed."
                ),
                CreateStageHistory(
                    tenantId,
                    opp3Id,
                    pipeline.Id,
                    qualificationStage.StageKey,
                    solutionFitStage.StageKey,
                    qualificationStage.LabelEn,
                    solutionFitStage.LabelEn,
                    OpportunityStageTransitionKind.AdjacentForward,
                    adminUserId,
                    utcNow.AddDays(-8),
                    "Naming rights inventory scope aligned."
                )
            );
        }

        // Opportunity 4: Active in Proposal (Stage 4)
        var opp4Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmOpportunity", 4);
        if (!await context.Opportunities.IgnoreQueryFilters().AnyAsync(o => o.Id == opp4Id, ct))
        {
            await context.Opportunities.AddAsync(
                new CrmOpportunity
                {
                    Id = opp4Id,
                    TenantId = tenantId,
                    Title = "Global Energy Annual Pitch Advertising",
                    DealKind = DealKind.NewBusiness,
                    AccountId = account1Id,
                    PartyId = DevSeedConstants.VendorProSportPartyId,
                    PipelineId = pipeline.Id,
                    StageId = proposalStage.Id,
                    StageKey = proposalStage.StageKey,
                    StageLabelEnSnapshot = proposalStage.LabelEn,
                    StageLabelArSnapshot = proposalStage.LabelAr,
                    PipelineVersionSnapshot = 1,
                    Status = OpportunityStatus.Open,
                    EstimatedAmount = 620000m,
                    CurrencyCode = "EGP",
                    TargetCloseDate = utcNow.AddDays(20),
                    OwnerUserId = adminUserId,
                    CreatedAt = utcNow.AddDays(-30),
                    ModifiedAt = utcNow.AddDays(-4),
                },
                ct
            );

            await context.OpportunityStageHistory.AddRangeAsync(
                CreateStageHistory(
                    tenantId,
                    opp4Id,
                    pipeline.Id,
                    null,
                    discoveryStage.StageKey,
                    null,
                    discoveryStage.LabelEn,
                    OpportunityStageTransitionKind.Created,
                    adminUserId,
                    utcNow.AddDays(-30),
                    null
                ),
                CreateStageHistory(
                    tenantId,
                    opp4Id,
                    pipeline.Id,
                    discoveryStage.StageKey,
                    proposalStage.StageKey,
                    discoveryStage.LabelEn,
                    proposalStage.LabelEn,
                    OpportunityStageTransitionKind.OverrideSkipForward,
                    adminUserId,
                    utcNow.AddDays(-4),
                    "Accelerated fast-track approval per commercial director.",
                    usedOverride: true
                )
            );
        }
    }

    private static CrmOpportunityStageHistory CreateStageHistory(
        Guid tenantId,
        Guid opportunityId,
        Guid pipelineId,
        string? fromStageKey,
        string toStageKey,
        string? fromLabelEn,
        string toLabelEn,
        OpportunityStageTransitionKind kind,
        Guid actorUserId,
        DateTime occurredAtUtc,
        string? reason,
        bool usedOverride = false
    )
    {
        string? fromLabelAr = null;
        string? toLabelAr = null;
        if (
            fromStageKey != null
            && CrmPipelineSeedCatalog.TryGetCanonicalStageLabelAr(fromStageKey, out var cFromAr)
        )
        {
            fromLabelAr = cFromAr;
        }
        if (CrmPipelineSeedCatalog.TryGetCanonicalStageLabelAr(toStageKey, out var cToAr))
        {
            toLabelAr = cToAr;
        }

        return new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            OpportunityId = opportunityId,
            PipelineId = pipelineId,
            PipelineVersion = 1,
            FromStageKey = fromStageKey,
            ToStageKey = toStageKey,
            FromStageLabelEnSnapshot = fromLabelEn,
            ToStageLabelEnSnapshot = toLabelEn,
            FromStageLabelArSnapshot = fromLabelAr,
            ToStageLabelArSnapshot = toLabelAr,
            FromStatus = OpportunityStatus.Open,
            ToStatus = OpportunityStatus.Open,
            TransitionKind = kind,
            UsedStageOverride = usedOverride,
            Reason = reason,
            ActorUserId = actorUserId,
            OccurredAtUtc = occurredAtUtc,
        };
    }
}
