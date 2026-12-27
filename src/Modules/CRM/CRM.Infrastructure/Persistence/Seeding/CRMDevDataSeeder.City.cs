using Core.Infrastructure.Architecture;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CRM.Infrastructure.Persistence.Seeding;

/// <summary>
/// City FC tenant development data seeding helpers for <see cref="CRMDevDataSeeder"/>.
/// </summary>
public partial class CRMDevDataSeeder
{
    private static async Task SeedCityCrmDataAsync(
        CRMDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        var tenantId = DevSeedConstants.CityTenantId;
        var userId = DevSeedConstants.CitySuperUserId;
        var utcNow = DateTime.UtcNow;

        var pipeline = await context
            .Pipelines.IgnoreQueryFilters()
            .Include(p => p.Stages)
            .FirstOrDefaultAsync(p => p.TenantId == tenantId && p.Key == "default", ct);

        if (pipeline == null || pipeline.Stages.Count == 0)
            return;

        var stagesByKey = pipeline.Stages.ToDictionary(s => s.StageKey);
        var discoveryStage = stagesByKey["default.discovery"];
        var negotiationStage = stagesByKey["default.negotiation"];

        // 1. Commercial Account & Contact (Contacts Projections)
        var account1Id = DevSeedConstants.CreateDeterministicGuid(
            tenantId,
            "CrmAccountContactRef",
            1
        );
        if (
            !await context
                .AccountContactRefs.IgnoreQueryFilters()
                .AnyAsync(a => a.Id == account1Id, ct)
        )
        {
            var account1 = new CrmAccountContactRef
            {
                Id = account1Id,
                TenantId = tenantId,
                CanonicalContactId = DevSeedConstants.VendorProSportContactId,
                ContactTypeSnapshot = ContactTypeSnapshot.Organization,
                CommercialTierCode = "Pro",
                PreferredCurrencyCode = "SAR",
                OwnerUserId = userId,
                CommercialNotes =
                    "Equipment and performance gear supplier for City FC senior squad and academy.",
                CreatedAt = utcNow.AddMonths(-2),
                ModifiedAt = utcNow.AddMonths(-1),
            };
            await context.AccountContactRefs.AddAsync(account1, ct);

            await context.ContactCorrelations.AddAsync(
                new CrmContactOperationCorrelation
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    CrmEntityType = "AccountContactRef",
                    CrmEntityId = account1Id,
                    CanonicalContactId = DevSeedConstants.VendorProSportContactId,
                    CorrelationKind = "DirectLink",
                    CorrelatedAtUtc = utcNow.AddMonths(-2),
                    CreatedAt = utcNow.AddMonths(-2),
                    ModifiedAt = utcNow.AddMonths(-2),
                },
                ct
            );
        }

        var contact1Id = DevSeedConstants.CreateDeterministicGuid(
            tenantId,
            "CrmPersonContactRef",
            1
        );
        if (
            !await context
                .PersonContactRefs.IgnoreQueryFilters()
                .AnyAsync(c => c.Id == contact1Id, ct)
        )
        {
            var contact1 = new CrmPersonContactRef
            {
                Id = contact1Id,
                TenantId = tenantId,
                PersonContactId = DevSeedConstants.CoachTarekContactId,
                PrimaryAccountId = account1Id,
                JobTitleSnapshot = "Technical Director",
                DepartmentName = "Academy Operations",
                OwnerUserId = userId,
                CommercialNotes =
                    "Oversees training technology and academy licensing negotiations.",
                CreatedAt = utcNow.AddMonths(-2),
                ModifiedAt = utcNow.AddMonths(-1),
            };
            await context.PersonContactRefs.AddAsync(contact1, ct);

            await context.ContactCorrelations.AddAsync(
                new CrmContactOperationCorrelation
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    CrmEntityType = "PersonContactRef",
                    CrmEntityId = contact1Id,
                    CanonicalContactId = DevSeedConstants.CoachTarekContactId,
                    CorrelationKind = "DirectLink",
                    CorrelatedAtUtc = utcNow.AddMonths(-2),
                    CreatedAt = utcNow.AddMonths(-2),
                    ModifiedAt = utcNow.AddMonths(-2),
                },
                ct
            );
        }

        // 2. Leads across statuses
        var lead1Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmLead", 1);
        if (!await context.Leads.IgnoreQueryFilters().AnyAsync(l => l.Id == lead1Id, ct))
        {
            await context.Leads.AddAsync(
                new CrmLead
                {
                    Id = lead1Id,
                    TenantId = tenantId,
                    Title = "Gulf Sports Technology Partnership 2026",
                    CompanyName = "Gulf SportTech Solutions",
                    ContactName = "Fahad Al-Otaibi",
                    FirstName = "Fahad",
                    LastName = "Al-Otaibi",
                    Email = "fahad.otaibi@gulfsporttech.example",
                    Phone = "+966501112233",
                    EstimatedValue = 120000m,
                    Currency = "SAR",
                    Source = "Pitch Day",
                    Notes = "Interested in integrating tracking vests with academy match analysis.",
                    Status = LeadStatus.Working,
                    OwnerUserId = userId,
                    CreatedAt = utcNow.AddDays(-5),
                    ModifiedAt = utcNow.AddDays(-2),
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
                Title = "Regional Scout Tour Sponsorship",
                CompanyName = "Riyadh Energy Drinks",
                ContactName = "Sultan Al-Dossari",
                FirstName = "Sultan",
                LastName = "Al-Dossari",
                Email = "sultan@riyadhenergy.example",
                Phone = "+966504445566",
                EstimatedValue = 85000m,
                Currency = "SAR",
                Source = "Inbound Web",
                Notes = "Exclusive hydration partner for youth regional showcase tournaments.",
                Status = LeadStatus.Qualified,
                OwnerUserId = userId,
                CreatedAt = utcNow.AddDays(-10),
                ModifiedAt = utcNow.AddDays(-3),
            };
            lead2.Qualify(userId, "Confirmed marketing budget and tournament alignment.");
            await context.Leads.AddAsync(lead2, ct);
        }

        var lead3Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmLead", 3);
        if (!await context.Leads.IgnoreQueryFilters().AnyAsync(l => l.Id == lead3Id, ct))
        {
            await context.Leads.AddAsync(
                new CrmLead
                {
                    Id = lead3Id,
                    TenantId = tenantId,
                    Title = "Summer Training Camp Group Registration",
                    CompanyName = "Al-Amal School Network",
                    ContactName = "Mona Al-Ghamdi",
                    FirstName = "Mona",
                    LastName = "Al-Ghamdi",
                    Email = "m.ghamdi@alamalschools.example",
                    Phone = "+966507778899",
                    EstimatedValue = 45000m,
                    Currency = "SAR",
                    Source = "Referral",
                    Notes = "Inquiry for 150 students summer intensive football camp.",
                    Status = LeadStatus.New,
                    OwnerUserId = userId,
                    CreatedAt = utcNow.AddDays(-1),
                    ModifiedAt = utcNow.AddDays(-1),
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
                Title = "City FC Performance Analytics Software License",
                DealKind = DealKind.NewBusiness,
                PipelineId = pipeline.Id,
                StageId = discoveryStage.Id,
                StageKey = discoveryStage.StageKey,
                StageLabelEnSnapshot = discoveryStage.LabelEn,
                StageLabelArSnapshot = discoveryStage.LabelAr,
                PipelineVersionSnapshot = 1,
                Status = OpportunityStatus.Open,
                EstimatedAmount = 65000m,
                CurrencyCode = "SAR",
                TargetCloseDate = utcNow.AddMonths(1),
                OwnerUserId = userId,
                CreatedAt = utcNow.AddDays(-3),
                ModifiedAt = utcNow.AddDays(-3),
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
                CanonicalContactId = DevSeedConstants.VendorProSportContactId,
                Title = "ProSport Annual Training Kit Expansion",
                DealKind = DealKind.Expansion,
                PipelineId = pipeline.Id,
                StageId = negotiationStage.Id,
                StageKey = negotiationStage.StageKey,
                StageLabelEnSnapshot = negotiationStage.LabelEn,
                StageLabelArSnapshot = negotiationStage.LabelAr,
                PipelineVersionSnapshot = 1,
                Status = OpportunityStatus.Open,
                EstimatedAmount = 140000m,
                CurrencyCode = "SAR",
                TargetCloseDate = utcNow.AddDays(14),
                OwnerUserId = userId,
                CreatedAt = utcNow.AddDays(-20),
                ModifiedAt = utcNow.AddDays(-2),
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
                    AccountId = account1Id,
                    OpportunityId = opp2Id,
                    CanonicalContactId = DevSeedConstants.VendorProSportContactId,
                    ActivityKind = SalesActivityKind.MeetingLog,
                    Summary = "Kit supply commercial negotiation with Coach Tarek",
                    BodyText =
                        "Reviewed apparel volume specifications for academy teams. ProSport agreed to provide 10% volume discount on next season order.",
                    ContainsPii = false,
                    ActorUserId = userId,
                    ActorDisplaySnapshot = "City User",
                    OccurredAtUtc = utcNow.AddDays(-4),
                    IsActive = true,
                },
                ct
            );
        }
    }
}
