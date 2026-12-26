using Core.Infrastructure.Architecture;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.Persistence.Seeding;

/// <summary>
/// Closed-won/closed-lost deal and commercial sales activity seed helpers for the sovereign
/// <c>SCRIPE</c> internal tenant under <see cref="CRMDevDataSeeder"/>.
/// </summary>
public partial class CRMDevDataSeeder
{
    private static async Task SeedScripeClosedOpportunitiesAsync(
        CRMDbContext context,
        Guid tenantId,
        Guid adminUserId,
        string currency,
        DateTime utcNow,
        CrmPipeline pipeline,
        CrmPipelineStage proposal,
        CrmPipelineStage negotiation,
        ScripeSeededAccountIds accounts,
        Guid opp5WonId,
        Guid opp6LostId,
        CancellationToken ct
    )
    {
        var existingOpp5 = await context
            .Opportunities.IgnoreQueryFilters()
            .FirstOrDefaultAsync(o => o.Id == opp5WonId, ct);
        if (existingOpp5 is null)
        {
            await context.Opportunities.AddAsync(
                new CrmOpportunity
                {
                    Id = opp5WonId,
                    TenantId = tenantId,
                    Title = "Gezira Heritage Club Venue & Member Portal License",
                    DealKind = DealKind.NewBusiness,
                    HqOutcomeKind = HqOutcomeKind.NewSaaS,
                    AccountId = accounts.HeritageClubAccountId,
                    PartyId = DevSeedConstants.GetScripeDemoHeritageClubOrgPartyId(tenantId),
                    PipelineId = pipeline.Id,
                    StageId = negotiation.Id,
                    StageKey = negotiation.StageKey,
                    StageLabelEnSnapshot = negotiation.LabelEn,
                    StageLabelArSnapshot = negotiation.LabelAr,
                    PipelineVersionSnapshot = 1,
                    LastActiveStageKey = negotiation.StageKey,
                    SolutionFitConfirmed = true,
                    Status = OpportunityStatus.Won,
                    EstimatedAmount = 540000m,
                    CurrencyCode = currency,
                    TargetCloseDate = utcNow.AddDays(-5),
                    ClosedAtUtc = utcNow.AddDays(-3),
                    ClosedByUserId = adminUserId,
                    CloseNotes =
                        "Annual enterprise subscription executed in EGP with onboarding kickoff scheduled.",
                    OwnerUserId = adminUserId,
                    CreatedAt = utcNow.AddDays(-45),
                    ModifiedAt = utcNow.AddDays(-3),
                },
                ct
            );

            await context.OpportunityStageHistory.AddAsync(
                new CrmOpportunityStageHistory
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    OpportunityId = opp5WonId,
                    PipelineId = pipeline.Id,
                    PipelineVersion = 1,
                    FromStageKey = negotiation.StageKey,
                    ToStageKey = negotiation.StageKey,
                    FromStageLabelEnSnapshot = negotiation.LabelEn,
                    ToStageLabelEnSnapshot = negotiation.LabelEn,
                    FromStageLabelArSnapshot = negotiation.LabelAr,
                    ToStageLabelArSnapshot = negotiation.LabelAr,
                    FromStatus = OpportunityStatus.Open,
                    ToStatus = OpportunityStatus.Won,
                    TransitionKind = OpportunityStageTransitionKind.ClosedWon,
                    Reason = "Signed enterprise agreement and initial EGP settlement received.",
                    ActorUserId = adminUserId,
                    OccurredAtUtc = utcNow.AddDays(-3),
                },
                ct
            );
        }
        else
        {
            HealSeededOpportunityAccountIfNeeded(
                existingOpp5,
                accounts.ClubAccountId,
                DevSeedConstants.GetScripeDemoClubOrgContactId(tenantId),
                accounts.HeritageClubAccountId,
                DevSeedConstants.GetScripeDemoHeritageClubOrgPartyId(tenantId)
            );
        }

        var existingOpp6 = await context
            .Opportunities.IgnoreQueryFilters()
            .FirstOrDefaultAsync(o => o.Id == opp6LostId, ct);
        if (existingOpp6 is null)
        {
            await context.Opportunities.AddAsync(
                new CrmOpportunity
                {
                    Id = opp6LostId,
                    TenantId = tenantId,
                    Title = "Delta Regional Gym Franchise Legacy Migration",
                    DealKind = DealKind.NewBusiness,
                    AccountId = accounts.DeltaGymAccountId,
                    PartyId = DevSeedConstants.GetScripeDemoDeltaGymOrgPartyId(tenantId),
                    PipelineId = pipeline.Id,
                    StageId = proposal.Id,
                    StageKey = proposal.StageKey,
                    StageLabelEnSnapshot = proposal.LabelEn,
                    StageLabelArSnapshot = proposal.LabelAr,
                    PipelineVersionSnapshot = 1,
                    LastActiveStageKey = proposal.StageKey,
                    Status = OpportunityStatus.Lost,
                    EstimatedAmount = 190000m,
                    CurrencyCode = currency,
                    TargetCloseDate = utcNow.AddDays(-8),
                    ClosedAtUtc = utcNow.AddDays(-6),
                    ClosedByUserId = DevSeedConstants.GetScripeCrmManagerAdminId(tenantId),
                    LossReasonCode = "TIMING_DEFERRED",
                    CompetitorName = "In-House Legacy ERP",
                    CloseNotes = "Prospect deferred digital transformation until Q3 budget cycle.",
                    OwnerUserId = DevSeedConstants.GetScripeCrmManagerAdminId(tenantId),
                    CreatedAt = utcNow.AddDays(-40),
                    ModifiedAt = utcNow.AddDays(-6),
                },
                ct
            );

            await context.OpportunityStageHistory.AddAsync(
                new CrmOpportunityStageHistory
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    OpportunityId = opp6LostId,
                    PipelineId = pipeline.Id,
                    PipelineVersion = 1,
                    FromStageKey = proposal.StageKey,
                    ToStageKey = proposal.StageKey,
                    FromStageLabelEnSnapshot = proposal.LabelEn,
                    ToStageLabelEnSnapshot = proposal.LabelEn,
                    FromStageLabelArSnapshot = proposal.LabelAr,
                    ToStageLabelArSnapshot = proposal.LabelAr,
                    FromStatus = OpportunityStatus.Open,
                    ToStatus = OpportunityStatus.Lost,
                    TransitionKind = OpportunityStageTransitionKind.ClosedLost,
                    Reason = "Deferred by client until next fiscal year.",
                    ActorUserId = DevSeedConstants.GetScripeCrmManagerAdminId(tenantId),
                    OccurredAtUtc = utcNow.AddDays(-6),
                },
                ct
            );
        }
        else
        {
            HealSeededOpportunityAccountIfNeeded(
                existingOpp6,
                accounts.FederationAccountId,
                DevSeedConstants.GetScripeDemoFederationOrgContactId(tenantId),
                accounts.DeltaGymAccountId,
                DevSeedConstants.GetScripeDemoDeltaGymOrgPartyId(tenantId)
            );
            HealSeededOpportunityAccountIfNeeded(
                existingOpp6,
                accounts.ClubAccountId,
                DevSeedConstants.GetScripeDemoClubOrgContactId(tenantId),
                accounts.DeltaGymAccountId,
                DevSeedConstants.GetScripeDemoDeltaGymOrgPartyId(tenantId)
            );
        }
    }

    private static async Task SeedScripeSalesActivitiesAsync(
        CRMDbContext context,
        Guid tenantId,
        Guid adminUserId,
        DateTime utcNow,
        ScripeSeededAccountIds accounts,
        Guid leadNewId,
        (
            Guid Opp1Id,
            Guid Opp2Id,
            Guid Opp3Id,
            Guid Opp4Id,
            Guid Opp5WonId,
            Guid Opp6LostId
        ) oppIds,
        CancellationToken ct
    )
    {
        var activity2Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmSalesActivity", 2);
        var activity4Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmSalesActivity", 4);

        var activities = new CrmSalesActivity[]
        {
            new()
            {
                Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmSalesActivity", 1),
                TenantId = tenantId,
                AccountId = accounts.ClubAccountId,
                OpportunityId = oppIds.Opp1Id,
                PartyId = DevSeedConstants.GetScripeDemoClubOrgContactId(tenantId),
                ActivityKind = SalesActivityKind.Note,
                Summary = "Executive platform scoping session with Khaled El-Masry",
                BodyText =
                    "Aligned on multi-site pitch scheduling, Arabic/English member portals, and EGP invoicing workflows.",
                ContainsPii = false,
                ActorUserId = adminUserId,
                ActorDisplaySnapshot = "SCRIPE Admin (Founder HQ)",
                OccurredAtUtc = utcNow.AddDays(-10),
                IsActive = true,
            },
            new()
            {
                Id = activity2Id,
                TenantId = tenantId,
                AccountId = accounts.ResortAccountId,
                OpportunityId = oppIds.Opp4Id,
                PartyId = DevSeedConstants.GetScripeDemoResortOrgPartyId(tenantId),
                ActivityKind = SalesActivityKind.MeetingLog,
                Summary = "Live SCRIPE Demo Arena showcase and redline walkthrough",
                BodyText =
                    "Demonstrated real-time court hold countdowns and QR turnstile check-ins on SCRIPE Demo Arena.",
                ContainsPii = false,
                ActorUserId = adminUserId,
                ActorDisplaySnapshot = "SCRIPE Admin (Founder HQ)",
                OccurredAtUtc = utcNow.AddDays(-2),
                IsActive = true,
            },
            new()
            {
                Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmSalesActivity", 3),
                TenantId = tenantId,
                LeadId = leadNewId,
                ActivityKind = SalesActivityKind.CallLog,
                Summary = "Discovery qualification call with Cairo Padel Collective",
                BodyText =
                    "Confirmed 14 courts across two branches and requested EGP enterprise quotation.",
                ContainsPii = false,
                ActorUserId = DevSeedConstants.GetScripeCrmSalesRepAdminId(tenantId),
                ActorDisplaySnapshot = "Nourhan Zaki (Account Executive)",
                OccurredAtUtc = utcNow.AddHours(-18),
                IsActive = true,
            },
            new()
            {
                Id = activity4Id,
                TenantId = tenantId,
                AccountId = accounts.FederationAccountId,
                OpportunityId = oppIds.Opp2Id,
                PartyId = DevSeedConstants.GetScripeDemoFederationOrgContactId(tenantId),
                ActivityKind = SalesActivityKind.FollowUpLinked,
                Summary = "Follow-up: Deliver federation multi-venue SLA addendum",
                BodyText =
                    "Share updated EGP tier breakdown and onboarding timeline before next steering call.",
                WorkItemRefId = DevSeedConstants.CreateDeterministicGuid(
                    tenantId,
                    "CrmFollowUpWorkItem",
                    1
                ),
                ContainsPii = false,
                ActorUserId = DevSeedConstants.GetScripeCrmSalesRepAdminId(tenantId),
                ActorDisplaySnapshot = "Nourhan Zaki (Account Executive)",
                OccurredAtUtc = utcNow.AddHours(-6),
                IsActive = true,
            },
        };

        foreach (var act in activities)
        {
            var existing = await context
                .SalesActivities.IgnoreQueryFilters()
                .FirstOrDefaultAsync(a => a.Id == act.Id, ct);
            if (existing is null)
            {
                await context.SalesActivities.AddAsync(act, ct);
                continue;
            }

            if (existing.Id == activity2Id)
            {
                if (existing.AccountId == accounts.ClubAccountId)
                {
                    existing.AccountId = accounts.ResortAccountId;
                }

                if (existing.PartyId == DevSeedConstants.GetScripeDemoClubOrgContactId(tenantId))
                {
                    existing.PartyId = DevSeedConstants.GetScripeDemoResortOrgPartyId(tenantId);
                }
            }
            else if (
                existing.Id == activity4Id
                && existing.AccountId is null
                && existing.PartyId
                    == DevSeedConstants.GetScripeDemoFederationOrgContactId(tenantId)
            )
            {
                existing.AccountId = accounts.FederationAccountId;
            }
        }
    }
}
