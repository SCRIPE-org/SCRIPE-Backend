using Core.Infrastructure.Architecture;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CRM.Infrastructure.Persistence.Seeding;

/// <summary>
/// Arab Contractors FC (نادي المقاولون العرب) tenant development data seeding helpers for <see cref="CRMDevDataSeeder"/>.
/// </summary>
public partial class CRMDevDataSeeder
{
    private static async Task SeedArabContractorsCrmDataAsync(
        CRMDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        var tenantId = DevSeedConstants.ArabContractorsTenantId;
        var userId = DevSeedConstants.ArabContractorsSuperUserId;
        var utcNow = DateTime.UtcNow;

        var pipeline = await context
            .Pipelines.IgnoreQueryFilters()
            .Include(p => p.Stages)
            .FirstOrDefaultAsync(p => p.TenantId == tenantId && p.Key == "default", ct);

        if (pipeline == null || pipeline.Stages.Count == 0)
        {
            logger.LogWarning(
                "Default pipeline for Arab Contractors FC ({TenantId}) not found, skipping CRM seed.",
                tenantId
            );
            return;
        }

        var acfcSettings = await context
            .TenantSettings.IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.TenantId == tenantId && !s.IsDeleted, ct);
        if (acfcSettings == null)
        {
            await context.TenantSettings.AddAsync(
                new CrmTenantSettings
                {
                    Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmTenantSettings", 1),
                    TenantId = tenantId,
                    BaseCurrencyCode = "EGP",
                    DefaultDealCurrencyCode = "EGP",
                    AutoConvertAmountsToBase = true,
                    ShowDualCurrencyBadges = true,
                    StageGateStrictness = "strict",
                    RequireVerifiedContactOnProposal = true,
                    RequireCloseNotesOnWin = true,
                    DefaultLeadSource = "Inbound",
                    SlaLeadResponseHours = 4,
                    StalledDealThresholdDays = 14,
                    CustomFieldsConfigJson =
                        ArabContractorsOpportunitySeedBuilder.BuildGovernanceConfigJson(),
                    CreatedAt = utcNow.AddMonths(-3),
                    ModifiedAt = utcNow,
                },
                ct
            );
        }
        else if (
            string.IsNullOrWhiteSpace(acfcSettings.CustomFieldsConfigJson)
            || !acfcSettings.CustomFieldsConfigJson.Contains(
                "Ahmed Hassan",
                StringComparison.Ordinal
            )
        )
        {
            acfcSettings.CustomFieldsConfigJson =
                ArabContractorsOpportunitySeedBuilder.BuildGovernanceConfigJson();
            acfcSettings.AdvanceRowVersion();
        }

        var orgContact1Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "org", 1);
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
            await context.AccountContactRefs.AddAsync(
                new CrmAccountContactRef
                {
                    Id = account1Id,
                    TenantId = tenantId,
                    CanonicalContactId = orgContact1Id,
                    ContactTypeSnapshot = ContactTypeSnapshot.Organization,
                    CommercialTierCode = "Enterprise",
                    PreferredCurrencyCode = "EGP",
                    OwnerUserId = userId,
                    CommercialNotes =
                        "Strategic corporate sponsorship & youth academy partner for Arab Contractors FC.",
                    CreatedAt = utcNow.AddMonths(-3),
                    ModifiedAt = utcNow.AddMonths(-1),
                },
                ct
            );

            await context.ContactCorrelations.AddAsync(
                new CrmContactOperationCorrelation
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    CrmEntityType = "AccountContactRef",
                    CrmEntityId = account1Id,
                    CanonicalContactId = orgContact1Id,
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
            "CrmPersonContactRef",
            1
        );
        if (
            !await context
                .PersonContactRefs.IgnoreQueryFilters()
                .AnyAsync(c => c.Id == contact1Id, ct)
        )
        {
            await context.PersonContactRefs.AddAsync(
                new CrmPersonContactRef
                {
                    Id = contact1Id,
                    TenantId = tenantId,
                    PersonContactId = DevSeedConstants.AcfcCoachAhmedHassanContactId,
                    PrimaryAccountId = account1Id,
                    JobTitleSnapshot = "Head First-Team & Academy Coach",
                    DepartmentName = "Technical Football Operations",
                    OwnerUserId = userId,
                    CommercialNotes =
                        "Technical sponsor liaison for Othman Ahmed Othman Stadium academy camps.",
                    CreatedAt = utcNow.AddMonths(-3),
                    ModifiedAt = utcNow.AddMonths(-1),
                },
                ct
            );

            await context.ContactCorrelations.AddAsync(
                new CrmContactOperationCorrelation
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    CrmEntityType = "PersonContactRef",
                    CrmEntityId = contact1Id,
                    CanonicalContactId = DevSeedConstants.AcfcCoachAhmedHassanContactId,
                    CorrelationKind = "DirectLink",
                    CorrelatedAtUtc = utcNow.AddMonths(-3),
                    CreatedAt = utcNow.AddMonths(-3),
                    ModifiedAt = utcNow.AddMonths(-3),
                },
                ct
            );
        }

        var lead1Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmLead", 1);
        if (!await context.Leads.IgnoreQueryFilters().AnyAsync(l => l.Id == lead1Id, ct))
        {
            await context.Leads.AddAsync(
                new CrmLead
                {
                    Id = lead1Id,
                    TenantId = tenantId,
                    Title = "Othman Stadium LED Perimeter Sponsorship 2026",
                    CompanyName = "Orascom Construction Partners",
                    ContactName = "Khaled Mansour",
                    FirstName = "Khaled",
                    LastName = "Mansour",
                    Email = "khaled.mansour@orascompartners.example",
                    Phone = "+201122334455",
                    EstimatedValue = 450000m,
                    Currency = "EGP",
                    Source = "Inbound Web",
                    Notes = "Interested in full-season digital LED pitch perimeter branding.",
                    Status = LeadStatus.Working,
                    OwnerUserId = userId,
                    CreatedAt = utcNow.AddDays(-5),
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
                Title = "5th Settlement Corporate Padel League",
                CompanyName = "Cairo Engineering Holdings",
                ContactName = "Heba El-Sayed",
                FirstName = "Heba",
                LastName = "El-Sayed",
                Email = "heba@cairoengineering.example",
                Phone = "+201133445566",
                EstimatedValue = 180000m,
                Currency = "EGP",
                Source = "Referral",
                Notes = "Annual inter-company padel championship booking at 5th Settlement branch.",
                Status = LeadStatus.Qualified,
                OwnerUserId = userId,
                CreatedAt = utcNow.AddDays(-9),
                ModifiedAt = utcNow.AddDays(-2),
            };
            lead2.Qualify(userId, "Verified budget and confirmed Q4 dates.");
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
                    Title = "Winter Youth Football Trials Package",
                    CompanyName = "Nasr City International Schools",
                    ContactName = "Amira Tawfik",
                    FirstName = "Amira",
                    LastName = "Tawfik",
                    Email = "amira@nasrcityschools.example",
                    Phone = "+201144556677",
                    EstimatedValue = 95000m,
                    Currency = "EGP",
                    Source = "Outbound",
                    Notes = "School cohort registration for U-13 and U-15 football academy trials.",
                    Status = LeadStatus.New,
                    OwnerUserId = userId,
                    CreatedAt = utcNow.AddDays(-2),
                    ModifiedAt = utcNow.AddDays(-2),
                },
                ct
            );
        }

        await ArabContractorsOpportunitySeedBuilder.SeedOpportunitiesAndActivitiesAsync(
            context,
            pipeline,
            tenantId,
            userId,
            account1Id,
            orgContact1Id,
            utcNow,
            ct
        );
    }
}
