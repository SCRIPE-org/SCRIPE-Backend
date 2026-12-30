using Core.Infrastructure.Architecture;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.Persistence.Seeding;

/// <summary>
/// Negotiation, closed Won/Lost opportunities, and sales activity seeding helpers for Al-Ahly tenant in <see cref="CRMDevDataSeeder"/>.
/// </summary>
public partial class CRMDevDataSeeder
{
    private static async Task SeedAhlyClosedAndActivitiesAsync(
        CRMDbContext context,
        Guid tenantId,
        Guid userId,
        DateTime utcNow,
        CrmPipeline pipeline,
        Dictionary<string, CrmPipelineStage> stagesByKey,
        Guid account1Id,
        Guid leadNewId,
        Guid opp1Id,
        CancellationToken ct
    )
    {
        var proposalStage = stagesByKey["default.proposal"];
        var negotiationStage = stagesByKey["default.negotiation"];
        var opp2Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmOpportunity", 2);

        // Opportunity 5: Active in Negotiation (Stage 5)
        var opp5Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmOpportunity", 5);
        if (!await context.Opportunities.IgnoreQueryFilters().AnyAsync(o => o.Id == opp5Id, ct))
        {
            var opp5 = new CrmOpportunity
            {
                Id = opp5Id,
                TenantId = tenantId,
                Title = "Pharma Health Academy Wellness Sponsorship",
                DealKind = DealKind.Expansion,
                AccountId = account1Id,
                CanonicalContactId = DevSeedConstants.VendorProSportContactId,
                PipelineId = pipeline.Id,
                StageId = negotiationStage.Id,
                StageKey = negotiationStage.StageKey,
                StageLabelEnSnapshot = negotiationStage.LabelEn,
                StageLabelArSnapshot = negotiationStage.LabelAr,
                PipelineVersionSnapshot = 1,
                Status = OpportunityStatus.Open,
                EstimatedAmount = 380000m,
                CurrencyCode = "EGP",
                TargetCloseDate = utcNow.AddDays(10),
                OwnerUserId = userId,
                CreatedAt = utcNow.AddDays(-40),
                ModifiedAt = utcNow.AddDays(-2),
            };
            await context.Opportunities.AddAsync(opp5, ct);

            await context.OpportunityStageHistory.AddAsync(
                new CrmOpportunityStageHistory
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    OpportunityId = opp5Id,
                    PipelineId = pipeline.Id,
                    PipelineVersion = 1,
                    FromStageKey = proposalStage.StageKey,
                    ToStageKey = negotiationStage.StageKey,
                    FromStageLabelEnSnapshot = proposalStage.LabelEn,
                    ToStageLabelEnSnapshot = negotiationStage.LabelEn,
                    FromStageLabelArSnapshot = proposalStage.LabelAr,
                    ToStageLabelArSnapshot = negotiationStage.LabelAr,
                    FromStatus = OpportunityStatus.Open,
                    ToStatus = OpportunityStatus.Open,
                    TransitionKind = OpportunityStageTransitionKind.AdjacentForward,
                    Reason = "Final commercial clauses under legal review.",
                    ActorUserId = userId,
                    OccurredAtUtc = utcNow.AddDays(-2),
                },
                ct
            );
        }

        // Opportunity 6: Won Closed Deal
        var opp6Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmOpportunity", 6);
        if (!await context.Opportunities.IgnoreQueryFilters().AnyAsync(o => o.Id == opp6Id, ct))
        {
            var opp6 = new CrmOpportunity
            {
                Id = opp6Id,
                TenantId = tenantId,
                Title = "Cairo Beverage Co. Official Hydration Partner",
                DealKind = DealKind.NewBusiness,
                AccountId = account1Id,
                CanonicalContactId = DevSeedConstants.VendorProSportContactId,
                PipelineId = pipeline.Id,
                StageId = negotiationStage.Id,
                StageKey = negotiationStage.StageKey,
                StageLabelEnSnapshot = negotiationStage.LabelEn,
                StageLabelArSnapshot = negotiationStage.LabelAr,
                PipelineVersionSnapshot = 1,
                LastActiveStageKey = negotiationStage.StageKey,
                Status = OpportunityStatus.Won,
                EstimatedAmount = 500000m,
                CurrencyCode = "EGP",
                TargetCloseDate = utcNow.AddDays(-5),
                ClosedAtUtc = utcNow.AddDays(-2),
                ClosedByUserId = userId,
                CloseNotes =
                    "Multi-year hydration contract finalized and signed by club executive board.",
                OwnerUserId = userId,
                CreatedAt = utcNow.AddDays(-60),
                ModifiedAt = utcNow.AddDays(-2),
            };
            await context.Opportunities.AddAsync(opp6, ct);

            await context.OpportunityStageHistory.AddAsync(
                new CrmOpportunityStageHistory
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    OpportunityId = opp6Id,
                    PipelineId = pipeline.Id,
                    PipelineVersion = 1,
                    FromStageKey = negotiationStage.StageKey,
                    ToStageKey = negotiationStage.StageKey,
                    FromStageLabelEnSnapshot = negotiationStage.LabelEn,
                    ToStageLabelEnSnapshot = negotiationStage.LabelEn,
                    FromStageLabelArSnapshot = negotiationStage.LabelAr,
                    ToStageLabelArSnapshot = negotiationStage.LabelAr,
                    FromStatus = OpportunityStatus.Open,
                    ToStatus = OpportunityStatus.Won,
                    TransitionKind = OpportunityStageTransitionKind.ClosedWon,
                    Reason = "Contract signed and deposit received.",
                    ActorUserId = userId,
                    OccurredAtUtc = utcNow.AddDays(-2),
                },
                ct
            );
        }

        // Opportunity 7: Lost Closed Deal
        var opp7Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmOpportunity", 7);
        if (!await context.Opportunities.IgnoreQueryFilters().AnyAsync(o => o.Id == opp7Id, ct))
        {
            var opp7 = new CrmOpportunity
            {
                Id = opp7Id,
                TenantId = tenantId,
                Title = "Delta Logistics Academy Transport Fleet",
                DealKind = DealKind.NewBusiness,
                AccountId = account1Id,
                CanonicalContactId = DevSeedConstants.VendorProSportContactId,
                PipelineId = pipeline.Id,
                StageId = proposalStage.Id,
                StageKey = proposalStage.StageKey,
                StageLabelEnSnapshot = proposalStage.LabelEn,
                StageLabelArSnapshot = proposalStage.LabelAr,
                PipelineVersionSnapshot = 1,
                LastActiveStageKey = proposalStage.StageKey,
                Status = OpportunityStatus.Lost,
                EstimatedAmount = 220000m,
                CurrencyCode = "EGP",
                TargetCloseDate = utcNow.AddDays(-10),
                ClosedAtUtc = utcNow.AddDays(-6),
                ClosedByUserId = userId,
                LossReasonCode = "PRICE_COMPETITOR",
                CompetitorName = "TransCairo Fleet Solutions",
                CloseNotes =
                    "Competitor offered subsidized maintenance package that we could not match.",
                OwnerUserId = userId,
                CreatedAt = utcNow.AddDays(-50),
                ModifiedAt = utcNow.AddDays(-6),
            };
            await context.Opportunities.AddAsync(opp7, ct);

            await context.OpportunityStageHistory.AddAsync(
                new CrmOpportunityStageHistory
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    OpportunityId = opp7Id,
                    PipelineId = pipeline.Id,
                    PipelineVersion = 1,
                    FromStageKey = proposalStage.StageKey,
                    ToStageKey = proposalStage.StageKey,
                    FromStageLabelEnSnapshot = proposalStage.LabelEn,
                    ToStageLabelEnSnapshot = proposalStage.LabelEn,
                    FromStageLabelArSnapshot = proposalStage.LabelAr,
                    ToStageLabelArSnapshot = proposalStage.LabelAr,
                    FromStatus = OpportunityStatus.Open,
                    ToStatus = OpportunityStatus.Lost,
                    TransitionKind = OpportunityStageTransitionKind.ClosedLost,
                    Reason = "Competitor pricing advantage.",
                    ActorUserId = userId,
                    OccurredAtUtc = utcNow.AddDays(-6),
                },
                ct
            );
        }

        // 4. REALISTIC APPEND-ONLY SALES ACTIVITIES (SCRIPE-739 / D5/B)
        var act1Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmSalesActivity", 1);
        if (!await context.SalesActivities.IgnoreQueryFilters().AnyAsync(a => a.Id == act1Id, ct))
        {
            await context.SalesActivities.AddAsync(
                new CrmSalesActivity
                {
                    Id = act1Id,
                    TenantId = tenantId,
                    AccountId = account1Id,
                    CanonicalContactId = DevSeedConstants.VendorProSportContactId,
                    ActivityKind = SalesActivityKind.Note,
                    Summary = "Executive alignment on annual kit supply and sponsorship structure",
                    BodyText =
                        "Met with Farouk Abdel-Rahman at Ahly Gezira headquarters. Agreed in principle to extend youth kits and first team accessories through 2027.",
                    ContainsPii = false,
                    ActorUserId = userId,
                    ActorDisplaySnapshot = "Ahmed El-Shenawy (Commercial Director)",
                    OccurredAtUtc = utcNow.AddDays(-20),
                    IsActive = true,
                },
                ct
            );
        }

        var act2Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmSalesActivity", 2);
        if (!await context.SalesActivities.IgnoreQueryFilters().AnyAsync(a => a.Id == act2Id, ct))
        {
            await context.SalesActivities.AddAsync(
                new CrmSalesActivity
                {
                    Id = act2Id,
                    TenantId = tenantId,
                    AccountId = account1Id,
                    OpportunityId = opp1Id,
                    CanonicalContactId = DevSeedConstants.VendorProSportContactId,
                    ActivityKind = SalesActivityKind.MeetingLog,
                    Summary = "Official contract signing and marketing activation review",
                    BodyText =
                        "Full execution ceremony attended by board members. 500,000 EGP agreement finalized with initial 40% advance milestone.",
                    ContainsPii = false,
                    ActorUserId = userId,
                    ActorDisplaySnapshot = "Ahmed El-Shenawy (Commercial Director)",
                    OccurredAtUtc = utcNow.AddDays(-5),
                    IsActive = true,
                },
                ct
            );
        }

        var act3Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmSalesActivity", 3);
        if (!await context.SalesActivities.IgnoreQueryFilters().AnyAsync(a => a.Id == act3Id, ct))
        {
            await context.SalesActivities.AddAsync(
                new CrmSalesActivity
                {
                    Id = act3Id,
                    TenantId = tenantId,
                    LeadId = leadNewId,
                    ActivityKind = SalesActivityKind.CallLog,
                    Summary = "Inbound qualification call with Amr Mansour",
                    BodyText =
                        "Spoke for 25 minutes regarding branding inventory on youth pitches. Requested formal rate card and deck.",
                    ContainsPii = false,
                    ActorUserId = userId,
                    ActorDisplaySnapshot = "Ahmed El-Shenawy (Commercial Director)",
                    OccurredAtUtc = utcNow.AddDays(-1),
                    IsActive = true,
                },
                ct
            );
        }

        var act4Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmSalesActivity", 4);
        var act4WorkItemId = DevSeedConstants.CreateDeterministicGuid(
            tenantId,
            "CrmFollowUpWorkItem",
            1
        );
        var existingAct4 = await context
            .SalesActivities.IgnoreQueryFilters()
            .FirstOrDefaultAsync(a => a.Id == act4Id, ct);
        if (existingAct4 == null)
        {
            await context.SalesActivities.AddAsync(
                new CrmSalesActivity
                {
                    Id = act4Id,
                    TenantId = tenantId,
                    OpportunityId = opp2Id,
                    ActivityKind = SalesActivityKind.FollowUpLinked,
                    Summary = "Follow-up scheduled: Send updated cloud deployment specification",
                    BodyText =
                        "Technical team requested final architecture diagram before formal sign-off.",
                    WorkItemRefId = act4WorkItemId,
                    ContainsPii = false,
                    ActorUserId = DevSeedConstants.AhlyCrmSalesRepUserId,
                    ActorDisplaySnapshot = "Tamer Hosny (Sales Executive)",
                    OccurredAtUtc = utcNow.AddHours(-12),
                    IsActive = true,
                },
                ct
            );
        }
        else if (existingAct4.WorkItemRefId != act4WorkItemId)
        {
            existingAct4.WorkItemRefId = act4WorkItemId;
        }
    }
}
