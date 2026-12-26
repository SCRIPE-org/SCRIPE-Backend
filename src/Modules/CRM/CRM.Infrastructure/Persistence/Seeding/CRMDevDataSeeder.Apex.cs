using Core.Infrastructure.Architecture;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CRM.Infrastructure.Persistence.Seeding;

/// <summary>
/// Apex Aquatics tenant development data seeding helpers for <see cref="CRMDevDataSeeder"/>.
/// </summary>
public partial class CRMDevDataSeeder
{
    private static async Task SeedApexCrmDataAsync(
        CRMDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        var tenantId = DevSeedConstants.ApexTenantId;
        var adminUserId = DevSeedConstants.ApexSuperAdminId;
        var utcNow = DateTime.UtcNow;

        var pipeline = await context
            .Pipelines.IgnoreQueryFilters()
            .Include(p => p.Stages)
            .FirstOrDefaultAsync(p => p.TenantId == tenantId && p.Key == "default", ct);

        if (pipeline == null || pipeline.Stages.Count == 0)
            return;

        var stagesByKey = pipeline.Stages.ToDictionary(s => s.StageKey);
        var negotiationStage = stagesByKey["default.negotiation"];

        // 1. Commercial Account (PartyKernel Projections)
        var account1Id = DevSeedConstants.CreateDeterministicGuid(
            tenantId,
            "CrmAccountPartyRef",
            1
        );
        if (
            !await context
                .AccountPartyRefs.IgnoreQueryFilters()
                .AnyAsync(a => a.Id == account1Id, ct)
        )
        {
            var account1 = new CrmAccountPartyRef
            {
                Id = account1Id,
                TenantId = tenantId,
                PartyId = DevSeedConstants.PhysioSarahContactId,
                PartyTypeSnapshot = PartyTypeSnapshot.Person,
                CommercialTierCode = "Standard",
                PreferredCurrencyCode = "USD",
                OwnerUserId = adminUserId,
                CommercialNotes = "Aquatics recovery and rehabilitation services partnership.",
                CreatedAt = utcNow.AddMonths(-2),
                ModifiedAt = utcNow.AddMonths(-1),
            };
            await context.AccountPartyRefs.AddAsync(account1, ct);
        }

        // 2. Leads
        var lead1Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmLead", 1);
        if (!await context.Leads.IgnoreQueryFilters().AnyAsync(l => l.Id == lead1Id, ct))
        {
            await context.Leads.AddAsync(
                new CrmLead
                {
                    Id = lead1Id,
                    TenantId = tenantId,
                    Title = "High Performance Swim Camp Sponsorship",
                    CompanyName = "SpeedWave Gear",
                    ContactName = "David Miller",
                    FirstName = "David",
                    LastName = "Miller",
                    Email = "david.miller@speedwave.example",
                    Phone = "+15550192834",
                    EstimatedValue = 35000m,
                    Currency = "USD",
                    Source = "Inbound Web",
                    Notes = "Sponsorship inquiry for the Olympic trials preparation swim camp.",
                    Status = LeadStatus.Working,
                    OwnerUserId = adminUserId,
                    CreatedAt = utcNow.AddDays(-6),
                    ModifiedAt = utcNow.AddDays(-1),
                },
                ct
            );
        }

        var lead2Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmLead", 2);
        if (!await context.Leads.IgnoreQueryFilters().AnyAsync(l => l.Id == lead2Id, ct))
        {
            var lead2 = new CrmLead
            {
                Id = lead2Id,
                TenantId = tenantId,
                Title = "Hydrotherapy Research Pilot",
                CompanyName = "BioMetrics Labs",
                ContactName = "Elena Rostova",
                FirstName = "Elena",
                LastName = "Rostova",
                Email = "elena@biometricslabs.example",
                Phone = "+15550174829",
                EstimatedValue = 20000m,
                Currency = "USD",
                Source = "Referral",
                Notes = "Clinical study access request for pool facilities during off-peak hours.",
                Status = LeadStatus.Disqualified,
                DisqualificationReason =
                    "Facility schedule conflict during requested research hours.",
                DisqualificationReasonCode = "SCHEDULE_CONFLICT",
                DisqualifiedAtUtc = utcNow.AddDays(-7),
                QualificationDecision = QualificationDecision.Disqualified,
                OwnerUserId = adminUserId,
                CreatedAt = utcNow.AddDays(-14),
                ModifiedAt = utcNow.AddDays(-7),
            };
            await context.Leads.AddAsync(lead2, ct);
        }

        // 3. Opportunities
        var opp1Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmOpportunity", 1);
        if (!await context.Opportunities.IgnoreQueryFilters().AnyAsync(o => o.Id == opp1Id, ct))
        {
            var opp1 = new CrmOpportunity
            {
                Id = opp1Id,
                TenantId = tenantId,
                Title = "Apex National Championship Title Sponsor",
                DealKind = DealKind.NewBusiness,
                PipelineId = pipeline.Id,
                StageId = negotiationStage.Id,
                StageKey = negotiationStage.StageKey,
                StageLabelEnSnapshot = negotiationStage.LabelEn,
                StageLabelArSnapshot = negotiationStage.LabelAr,
                PipelineVersionSnapshot = 1,
                Status = OpportunityStatus.Open,
                EstimatedAmount = 50000m,
                CurrencyCode = "USD",
                TargetCloseDate = utcNow.AddDays(20),
                OwnerUserId = adminUserId,
                CreatedAt = utcNow.AddDays(-12),
                ModifiedAt = utcNow.AddDays(-2),
            };
            await context.Opportunities.AddAsync(opp1, ct);
        }

        // 4. Sales Activities
        var act1Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmSalesActivity", 1);
        if (!await context.SalesActivities.IgnoreQueryFilters().AnyAsync(a => a.Id == act1Id, ct))
        {
            await context.SalesActivities.AddAsync(
                new CrmSalesActivity
                {
                    Id = act1Id,
                    TenantId = tenantId,
                    OpportunityId = opp1Id,
                    ActivityKind = SalesActivityKind.MeetingLog,
                    Summary = "Title sponsorship contract terms discussion",
                    BodyText =
                        "Finalized broadcast rights allocation and timing banner placements with sponsor representatives.",
                    ContainsPii = false,
                    ActorUserId = adminUserId,
                    ActorDisplaySnapshot = "Apex Admin",
                    OccurredAtUtc = utcNow.AddDays(-2),
                    IsActive = true,
                },
                ct
            );
        }
    }
}
