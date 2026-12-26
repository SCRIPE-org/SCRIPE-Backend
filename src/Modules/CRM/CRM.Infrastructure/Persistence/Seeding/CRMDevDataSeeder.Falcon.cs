using Core.Infrastructure.Architecture;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CRM.Infrastructure.Persistence.Seeding;

/// <summary>
/// Desert Falcons tenant development data seeding helpers for <see cref="CRMDevDataSeeder"/>.
/// </summary>
public partial class CRMDevDataSeeder
{
    private static async Task SeedFalconCrmDataAsync(
        CRMDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        var tenantId = DevSeedConstants.FalconTenantId;
        var adminUserId = DevSeedConstants.FalconSuperAdminId;
        var utcNow = DateTime.UtcNow;

        var pipeline = await context
            .Pipelines.IgnoreQueryFilters()
            .Include(p => p.Stages)
            .FirstOrDefaultAsync(p => p.TenantId == tenantId && p.Key == "default", ct);

        if (pipeline == null || pipeline.Stages.Count == 0)
            return;

        var stagesByKey = pipeline.Stages.ToDictionary(s => s.StageKey);
        var solutionFitStage = stagesByKey["default.solution_fit"];
        var proposalStage = stagesByKey["default.proposal"];

        // 1. Commercial Account & Contact (PartyKernel Projections)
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
                CommercialTierCode = "Ultra",
                PreferredCurrencyCode = "AED",
                OwnerUserId = adminUserId,
                CommercialNotes =
                    "Specialized sports medicine and athletic recovery clinic for racquet athletes.",
                CreatedAt = utcNow.AddMonths(-3),
                ModifiedAt = utcNow.AddMonths(-1),
            };
            await context.AccountPartyRefs.AddAsync(account1, ct);

            await context.PartyCorrelations.AddAsync(
                new CrmPartyOperationCorrelation
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    CrmEntityType = "AccountPartyRef",
                    CrmEntityId = account1Id,
                    PartyId = DevSeedConstants.PhysioSarahContactId,
                    CorrelationKind = "DirectLink",
                    CorrelatedAtUtc = utcNow.AddMonths(-3),
                    CreatedAt = utcNow.AddMonths(-3),
                    ModifiedAt = utcNow.AddMonths(-3),
                },
                ct
            );
        }

        var contact1Id = DevSeedConstants.CreateDeterministicGuid(
            tenantId,
            "CrmContactPartyRef",
            1
        );
        if (
            !await context
                .ContactPartyRefs.IgnoreQueryFilters()
                .AnyAsync(c => c.Id == contact1Id, ct)
        )
        {
            var contact1 = new CrmContactPartyRef
            {
                Id = contact1Id,
                TenantId = tenantId,
                PersonPartyId = DevSeedConstants.CoachKarimPartyId,
                PrimaryAccountId = account1Id,
                JobTitleSnapshot = "Head Tennis Professional",
                DepartmentName = "Racquet Sports",
                OwnerUserId = adminUserId,
                CommercialNotes =
                    "Main advisor for premium racquet brand sponsorships and academy tournaments.",
                CreatedAt = utcNow.AddMonths(-3),
                ModifiedAt = utcNow.AddMonths(-1),
            };
            await context.ContactPartyRefs.AddAsync(contact1, ct);

            await context.PartyCorrelations.AddAsync(
                new CrmPartyOperationCorrelation
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    CrmEntityType = "ContactPartyRef",
                    CrmEntityId = contact1Id,
                    PartyId = DevSeedConstants.CoachKarimPartyId,
                    CorrelationKind = "DirectLink",
                    CorrelatedAtUtc = utcNow.AddMonths(-3),
                    CreatedAt = utcNow.AddMonths(-3),
                    ModifiedAt = utcNow.AddMonths(-3),
                },
                ct
            );
        }

        // 2. Leads
        var lead1Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmLead", 1);
        if (!await context.Leads.IgnoreQueryFilters().AnyAsync(l => l.Id == lead1Id, ct))
        {
            var lead1 = new CrmLead
            {
                Id = lead1Id,
                TenantId = tenantId,
                Title = "Dubai Corporate Padel League Sponsorship",
                CompanyName = "Emirates Financial Group",
                ContactName = "Rashid Al-Nuaimi",
                FirstName = "Rashid",
                LastName = "Al-Nuaimi",
                Email = "r.nuaimi@efg.example",
                Phone = "+971501234567",
                EstimatedValue = 150000m,
                Currency = "AED",
                Source = "Inbound Web",
                Notes = "Corporate tournament title naming rights for 12 corporate teams.",
                Status = LeadStatus.Qualified,
                OwnerUserId = adminUserId,
                CreatedAt = utcNow.AddDays(-7),
                ModifiedAt = utcNow.AddDays(-2),
            };
            lead1.Qualify(adminUserId, "Target tournament dates verified with venue scheduler.");
            await context.Leads.AddAsync(lead1, ct);
        }

        var lead2Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmLead", 2);
        if (!await context.Leads.IgnoreQueryFilters().AnyAsync(l => l.Id == lead2Id, ct))
        {
            await context.Leads.AddAsync(
                new CrmLead
                {
                    Id = lead2Id,
                    TenantId = tenantId,
                    Title = "Junior Academy Nutrition Partner",
                    CompanyName = "Oasis Bio-Health",
                    ContactName = "Laila Kassem",
                    FirstName = "Laila",
                    LastName = "Kassem",
                    Email = "laila@oasisbiohealth.example",
                    Phone = "+971509876543",
                    EstimatedValue = 60000m,
                    Currency = "AED",
                    Source = "Referral",
                    Notes = "Inquiry regarding energy nutrition stations on Falcon tennis courts.",
                    Status = LeadStatus.New,
                    OwnerUserId = adminUserId,
                    CreatedAt = utcNow.AddDays(-2),
                    ModifiedAt = utcNow.AddDays(-2),
                },
                ct
            );
        }

        // 3. Opportunities
        var opp1Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmOpportunity", 1);
        if (!await context.Opportunities.IgnoreQueryFilters().AnyAsync(o => o.Id == opp1Id, ct))
        {
            var opp1 = new CrmOpportunity
            {
                Id = opp1Id,
                TenantId = tenantId,
                Title = "Falcon Center Court Naming Rights",
                DealKind = DealKind.NewBusiness,
                PipelineId = pipeline.Id,
                StageId = proposalStage.Id,
                StageKey = proposalStage.StageKey,
                StageLabelEnSnapshot = proposalStage.LabelEn,
                StageLabelArSnapshot = proposalStage.LabelAr,
                PipelineVersionSnapshot = 1,
                Status = OpportunityStatus.Open,
                EstimatedAmount = 250000m,
                CurrencyCode = "AED",
                TargetCloseDate = utcNow.AddMonths(2),
                OwnerUserId = adminUserId,
                CreatedAt = utcNow.AddDays(-15),
                ModifiedAt = utcNow.AddDays(-2),
            };
            await context.Opportunities.AddAsync(opp1, ct);
        }

        var opp2Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmOpportunity", 2);
        if (!await context.Opportunities.IgnoreQueryFilters().AnyAsync(o => o.Id == opp2Id, ct))
        {
            var opp2 = new CrmOpportunity
            {
                Id = opp2Id,
                TenantId = tenantId,
                AccountId = account1Id,
                PartyId = DevSeedConstants.PhysioSarahContactId,
                Title = "Medical & Physio Exclusive Retainer",
                DealKind = DealKind.Renewal,
                PipelineId = pipeline.Id,
                StageId = solutionFitStage.Id,
                StageKey = solutionFitStage.StageKey,
                StageLabelEnSnapshot = solutionFitStage.LabelEn,
                StageLabelArSnapshot = solutionFitStage.LabelAr,
                PipelineVersionSnapshot = 1,
                Status = OpportunityStatus.Open,
                EstimatedAmount = 95000m,
                CurrencyCode = "AED",
                TargetCloseDate = utcNow.AddDays(30),
                OwnerUserId = adminUserId,
                CreatedAt = utcNow.AddDays(-10),
                ModifiedAt = utcNow.AddDays(-1),
            };
            await context.Opportunities.AddAsync(opp2, ct);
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
                    ActivityKind = SalesActivityKind.CallLog,
                    Summary = "Center Court naming rights proposal walk-through",
                    BodyText =
                        "Presented branded court rendering and digital LED board exposure to marketing director.",
                    ContainsPii = false,
                    ActorUserId = adminUserId,
                    ActorDisplaySnapshot = "Falcon Admin",
                    OccurredAtUtc = utcNow.AddDays(-3),
                    IsActive = true,
                },
                ct
            );
        }
    }
}
