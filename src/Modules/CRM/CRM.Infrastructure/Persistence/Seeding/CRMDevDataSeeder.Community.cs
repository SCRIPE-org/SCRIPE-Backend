using Core.Infrastructure.Architecture;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CRM.Infrastructure.Persistence.Seeding;

/// <summary>
/// Community Club tenant development data seeding helpers for <see cref="CRMDevDataSeeder"/>.
/// </summary>
public partial class CRMDevDataSeeder
{
    private static async Task SeedCommunityCrmDataAsync(
        CRMDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        var tenantId = DevSeedConstants.CommunityTenantId;
        var adminUserId = DevSeedConstants.CommunitySuperAdminId;
        var utcNow = DateTime.UtcNow;

        var pipeline = await context
            .Pipelines.IgnoreQueryFilters()
            .Include(p => p.Stages)
            .FirstOrDefaultAsync(p => p.TenantId == tenantId && p.Key == "default", ct);

        if (pipeline == null || pipeline.Stages.Count == 0)
            return;

        var discoveryStage = pipeline.Stages.FirstOrDefault(s => s.StageKey == "default.discovery");
        if (discoveryStage == null)
            return;

        // 0. Commercial Account (PartyKernel Projections)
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
                PartyId = DevSeedConstants.VendorProSportPartyId,
                PartyTypeSnapshot = PartyTypeSnapshot.Organization,
                CommercialTierCode = "Community",
                PreferredCurrencyCode = "EGP",
                OwnerUserId = adminUserId,
                CommercialNotes = "Community equipment supplier and sports apparel vendor partner.",
                CreatedAt = utcNow.AddMonths(-2),
                ModifiedAt = utcNow.AddMonths(-1),
            };
            await context.AccountPartyRefs.AddAsync(account1, ct);
        }

        // 1. Leads
        var lead1Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmLead", 1);
        if (!await context.Leads.IgnoreQueryFilters().AnyAsync(l => l.Id == lead1Id, ct))
        {
            await context.Leads.AddAsync(
                new CrmLead
                {
                    Id = lead1Id,
                    TenantId = tenantId,
                    Title = "Neighborhood Youth League Trophy Sponsor",
                    CompanyName = "Al-Nour Bakery & Sweets",
                    ContactName = "Hassan Ibrahim",
                    FirstName = "Hassan",
                    LastName = "Ibrahim",
                    Email = "hassan.ibrahim@alnourbakery.example",
                    Phone = "+201209876543",
                    EstimatedValue = 15000m,
                    Currency = "EGP",
                    Source = "Referral",
                    Notes =
                        "Local bakery interested in sponsoring medals and trophies for community youth tournament.",
                    Status = LeadStatus.New,
                    OwnerUserId = adminUserId,
                    CreatedAt = utcNow.AddDays(-3),
                    ModifiedAt = utcNow.AddDays(-3),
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
                Title = "Community Fitness Day Water Sponsor",
                CompanyName = "Pure Spring Waters",
                ContactName = "Salma Fathy",
                FirstName = "Salma",
                LastName = "Fathy",
                Email = "salma.fathy@purespring.example",
                Phone = "+201201122334",
                EstimatedValue = 8000m,
                Currency = "EGP",
                Source = "Inbound Web",
                Notes =
                    "Providing branded water stations and event hydration for the community fitness weekend.",
                Status = LeadStatus.Qualified,
                OwnerUserId = adminUserId,
                CreatedAt = utcNow.AddDays(-5),
                ModifiedAt = utcNow.AddDays(-1),
            };
            lead2.Qualify(adminUserId, "Confirmed event date and logistical delivery plan.");
            await context.Leads.AddAsync(lead2, ct);
        }

        // 2. Opportunity
        var opp1Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmOpportunity", 1);
        if (!await context.Opportunities.IgnoreQueryFilters().AnyAsync(o => o.Id == opp1Id, ct))
        {
            var opp1 = new CrmOpportunity
            {
                Id = opp1Id,
                TenantId = tenantId,
                Title = "Community Ground Perimeter Banner Advertisement",
                DealKind = DealKind.NewBusiness,
                PipelineId = pipeline.Id,
                StageId = discoveryStage.Id,
                StageKey = discoveryStage.StageKey,
                StageLabelEnSnapshot = discoveryStage.LabelEn,
                StageLabelArSnapshot = discoveryStage.LabelAr,
                PipelineVersionSnapshot = 1,
                Status = OpportunityStatus.Open,
                EstimatedAmount = 12000m,
                CurrencyCode = "EGP",
                TargetCloseDate = utcNow.AddDays(25),
                OwnerUserId = adminUserId,
                CreatedAt = utcNow.AddDays(-4),
                ModifiedAt = utcNow.AddDays(-4),
            };
            await context.Opportunities.AddAsync(opp1, ct);
        }

        // 3. Sales Activity
        var act1Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmSalesActivity", 1);
        if (!await context.SalesActivities.IgnoreQueryFilters().AnyAsync(a => a.Id == act1Id, ct))
        {
            await context.SalesActivities.AddAsync(
                new CrmSalesActivity
                {
                    Id = act1Id,
                    TenantId = tenantId,
                    LeadId = lead1Id,
                    ActivityKind = SalesActivityKind.CallLog,
                    Summary = "Initial discussion with Hassan Ibrahim regarding trophy sponsorship",
                    BodyText =
                        "Discussed tournament timeline and trophy branding requirements. Hassan will review options with his partner.",
                    ContainsPii = false,
                    ActorUserId = adminUserId,
                    ActorDisplaySnapshot = "Community Admin",
                    OccurredAtUtc = utcNow.AddDays(-2),
                    IsActive = true,
                },
                ct
            );
        }
    }
}
