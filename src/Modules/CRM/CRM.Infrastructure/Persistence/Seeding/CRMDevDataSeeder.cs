using Core.Infrastructure.Architecture;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CRM.Infrastructure.Persistence.Seeding;

/// <summary>
/// Development data seeder for CRM module.
/// Seeds rich, realistic leads across all 5 statuses (New, Working, Qualified, Converted, Disqualified),
/// linked PartyKernel projections (AccountPartyRef, ContactPartyRef, PartyCorrelations),
/// and commercial opportunities across all 5 active stages plus terminal Won and Lost deals
/// with complete audit-compliant stage transition history.
/// </summary>
public partial class CRMDevDataSeeder : IModuleDevDataSeeder
{
    public string ModuleName => "CRM";
    public int Order => 80;

    public async Task SeedDevAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("CRMDevDataSeeder");
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<CRMDbContext>();

        logger.LogInformation("🌱 Seeding CRM development test data...");

        await EnsureAhlyCrmUsersAndRolesAsync(serviceProvider, logger, ct);

        foreach (var tenantId in DevSeedConstants.AllTenantIds)
        {
            await CRMModuleSeeder.SeedDefaultPipelineAsync(context, logger, tenantId, ct);
        }

        await SeedAhlyCrmDataAsync(context, logger, ct);
        await SeedCityCrmDataAsync(context, logger, ct);
        await SeedFalconCrmDataAsync(context, logger, ct);
        await SeedApexCrmDataAsync(context, logger, ct);
        await SeedCommunityCrmDataAsync(context, logger, ct);

        await context.SaveChangesAsync(ct);
        logger.LogInformation("CRM development seeding complete ✅");
    }

    /// <summary>
    /// Ensures Ahly CRM Manager and Sales Rep users and roles exist idempotently.
    /// Delegates to IdentityDevDataSeeder which owns the Identity schema and entities.
    /// </summary>
    public static async Task EnsureAhlyCrmUsersAndRolesAsync(IServiceProvider serviceProvider, ILogger logger, CancellationToken ct = default)
    {
        var identitySeeder = serviceProvider.GetServices<IModuleDevDataSeeder>().FirstOrDefault(s => s.ModuleName == "Identity");
        if (identitySeeder != null)
        {
            logger.LogInformation("Ensuring Ahly CRM Manager and Sales Rep roles and personas via IdentityDevDataSeeder...");
            await identitySeeder.SeedDevAsync(serviceProvider, ct);
        }
    }

    private static async Task SeedAhlyCrmDataAsync(CRMDbContext context, ILogger logger, CancellationToken ct)
    {
        var tenantId = DevSeedConstants.AhlyTenantId;
        var adminUserId = DevSeedConstants.AhlySuperAdminId;
        var utcNow = DateTime.UtcNow;

        var pipeline = await context.Pipelines
            .IgnoreQueryFilters()
            .Include(p => p.Stages)
            .FirstOrDefaultAsync(p => p.TenantId == tenantId && p.Key == "default", ct);

        if (pipeline == null || pipeline.Stages.Count == 0)
        {
            logger.LogWarning("Default pipeline for tenant {TenantId} not found, skipping opportunity seed.", tenantId);
            return;
        }

        var stagesByKey = pipeline.Stages.ToDictionary(s => s.StageKey);

        // 1. COMMERCIAL ACCOUNTS & CONTACTS (PartyKernel Projections)
        var account1Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmAccountPartyRef", 1);
        if (!await context.AccountPartyRefs.IgnoreQueryFilters().AnyAsync(a => a.Id == account1Id, ct))
        {
            await context.AccountPartyRefs.AddAsync(new CrmAccountPartyRef
            {
                Id = account1Id, TenantId = tenantId, PartyId = DevSeedConstants.VendorProSportPartyId,
                PartyTypeSnapshot = PartyTypeSnapshot.Organization, CommercialTierCode = "Enterprise",
                PreferredCurrencyCode = "EGP", OwnerUserId = adminUserId,
                CommercialNotes = "Official kit & equipment partner for youth and senior divisions.",
                CreatedAt = utcNow.AddMonths(-3), ModifiedAt = utcNow.AddMonths(-1)
            }, ct);

            await context.PartyCorrelations.AddAsync(new CrmPartyOperationCorrelation
            {
                Id = Guid.NewGuid(), TenantId = tenantId, CrmEntityType = "AccountPartyRef", CrmEntityId = account1Id,
                PartyId = DevSeedConstants.VendorProSportPartyId, CorrelationKind = "DirectLink",
                CorrelatedAtUtc = utcNow.AddMonths(-3), CreatedAt = utcNow.AddMonths(-3), ModifiedAt = utcNow.AddMonths(-3)
            }, ct);
        }

        var contact1Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmContactPartyRef", 1);
        if (!await context.ContactPartyRefs.IgnoreQueryFilters().AnyAsync(c => c.Id == contact1Id, ct))
        {
            await context.ContactPartyRefs.AddAsync(new CrmContactPartyRef
            {
                Id = contact1Id, TenantId = tenantId, PersonPartyId = DevSeedConstants.CoachTarekPartyId,
                PrimaryAccountId = account1Id, JobTitleSnapshot = "Technical Director",
                DepartmentName = "Commercial Operations", OwnerUserId = adminUserId,
                CommercialNotes = "Key technical evaluator for commercial and sponsorship contracts.",
                CreatedAt = utcNow.AddMonths(-3), ModifiedAt = utcNow.AddMonths(-1)
            }, ct);

            await context.PartyCorrelations.AddAsync(new CrmPartyOperationCorrelation
            {
                Id = Guid.NewGuid(), TenantId = tenantId, CrmEntityType = "ContactPartyRef", CrmEntityId = contact1Id,
                PartyId = DevSeedConstants.CoachTarekPartyId, CorrelationKind = "DirectLink",
                CorrelatedAtUtc = utcNow.AddMonths(-3), CreatedAt = utcNow.AddMonths(-3), ModifiedAt = utcNow.AddMonths(-3)
            }, ct);
        }

        var contact2Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmContactPartyRef", 2);
        if (!await context.ContactPartyRefs.IgnoreQueryFilters().AnyAsync(c => c.Id == contact2Id, ct))
        {
            await context.ContactPartyRefs.AddAsync(new CrmContactPartyRef
            {
                Id = contact2Id, TenantId = tenantId, PersonPartyId = DevSeedConstants.ParentFaroukPartyId,
                PrimaryAccountId = account1Id, JobTitleSnapshot = "Managing Director",
                DepartmentName = "Executive Board", OwnerUserId = adminUserId,
                CommercialNotes = "Authorized signatory for commercial sponsorships.",
                CreatedAt = utcNow.AddMonths(-2), ModifiedAt = utcNow.AddMonths(-1)
            }, ct);
        }

        // 2. REALISTIC LEADS ACROSS 5 LIFECYCLE STATUSES
        var leadNewId = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmLead", 1);
        if (!await context.Leads.IgnoreQueryFilters().AnyAsync(l => l.Id == leadNewId, ct))
        {
            await context.Leads.AddAsync(new CrmLead
            {
                Id = leadNewId,
                TenantId = tenantId,
                Title = "Corporate Academy Group Sponsorship 2027",
                CompanyName = "Red Sea Logistics Group",
                ContactName = "Amr Mansour",
                FirstName = "Amr",
                LastName = "Mansour",
                Email = "amr.mansour@redsealogistics.example",
                Phone = "+201012345678",
                EstimatedValue = 180000m,
                Currency = "EGP",
                Source = "Inbound Web",
                Notes = "Interested in branding rights for the youth academy season.",
                Status = LeadStatus.New,
                OwnerUserId = adminUserId,
                CreatedAt = utcNow.AddDays(-2),
                ModifiedAt = utcNow.AddDays(-2)
            }, ct);
        }

        var leadWorkingId = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmLead", 2);
        if (!await context.Leads.IgnoreQueryFilters().AnyAsync(l => l.Id == leadWorkingId, ct))
        {
            await context.Leads.AddAsync(new CrmLead
            {
                Id = leadWorkingId,
                TenantId = tenantId,
                Title = "Summer Football Camp Group Booking",
                CompanyName = "Modern English School Cairo",
                ContactName = "Laila El-Gammal",
                FirstName = "Laila",
                LastName = "El-Gammal",
                Email = "laila.g@mescairo.example",
                Phone = "+201023456789",
                EstimatedValue = 95000m,
                Currency = "EGP",
                Source = "Referral",
                Notes = "Meeting scheduled for next Tuesday with athletics coordinator.",
                Status = LeadStatus.Working,
                OwnerUserId = adminUserId,
                CreatedAt = utcNow.AddDays(-5),
                ModifiedAt = utcNow.AddDays(-1)
            }, ct);
        }

        var leadQualifiedId = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmLead", 3);
        if (!await context.Leads.IgnoreQueryFilters().AnyAsync(l => l.Id == leadQualifiedId, ct))
        {
            await context.Leads.AddAsync(new CrmLead
            {
                Id = leadQualifiedId,
                TenantId = tenantId,
                Title = "VIP Executive Pitch Hospitality Package",
                CompanyName = "Nile Valley Capital",
                ContactName = "Sherif Hashem",
                FirstName = "Sherif",
                LastName = "Hashem",
                Email = "s.hashem@nilevalley.example",
                Phone = "+201034567890",
                EstimatedValue = 320000m,
                Currency = "EGP",
                Source = "Direct Contact",
                Notes = "Budget approved by board. Proceeding to formal proposal.",
                Status = LeadStatus.Qualified,
                QualificationDecision = QualificationDecision.Qualified,
                QualifiedAtUtc = utcNow.AddDays(-3),
                QualifiedByUserId = adminUserId,
                QualificationNotes = "Commercial terms align with Q1 VIP inventory.",
                OwnerUserId = adminUserId,
                CreatedAt = utcNow.AddDays(-10),
                ModifiedAt = utcNow.AddDays(-3)
            }, ct);
        }

        var leadConvertedId = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmLead", 4);
        var convertedOppId = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmOpportunity", 1);
        if (!await context.Leads.IgnoreQueryFilters().AnyAsync(l => l.Id == leadConvertedId, ct))
        {
            await context.Leads.AddAsync(new CrmLead
            {
                Id = leadConvertedId,
                TenantId = tenantId,
                Title = "Kit & Apparel Multi-Year Partnership",
                CompanyName = "ProSport Athletic Equipment",
                ContactName = "Tarek El-Sayed",
                FirstName = "Tarek",
                LastName = "El-Sayed",
                Email = "tarek.coach@scripe-dev.local",
                Phone = "+201001122334",
                EstimatedValue = 750000m,
                Currency = "EGP",
                Source = "Partner Network",
                Status = LeadStatus.Converted,
                ConvertedAccountId = account1Id,
                ConvertedContactId = contact1Id,
                ConvertedOpportunityId = convertedOppId,
                QualifiedAtUtc = utcNow.AddDays(-14),
                QualifiedByUserId = adminUserId,
                QualificationDecision = QualificationDecision.Qualified,
                OwnerUserId = adminUserId,
                OrganizationPartyId = DevSeedConstants.VendorProSportPartyId,
                PersonPartyId = DevSeedConstants.CoachTarekPartyId,
                CreatedAt = utcNow.AddDays(-20),
                ModifiedAt = utcNow.AddDays(-14)
            }, ct);
        }

        var leadDisqualifiedId = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmLead", 5);
        if (!await context.Leads.IgnoreQueryFilters().AnyAsync(l => l.Id == leadDisqualifiedId, ct))
        {
            await context.Leads.AddAsync(new CrmLead
            {
                Id = leadDisqualifiedId,
                TenantId = tenantId,
                Title = "Single Pitch Weekend Tournament Hire",
                CompanyName = "Amateur Sunday League",
                ContactName = "Karim Zaki",
                FirstName = "Karim",
                LastName = "Zaki",
                Email = "karim.zaki@freemail.example",
                Phone = "+201056789012",
                EstimatedValue = 12000m,
                Currency = "EGP",
                Source = "Inbound Web",
                Status = LeadStatus.Disqualified,
                DisqualificationReason = "Budget below minimum enterprise threshold and weekend availability fully booked.",
                DisqualificationReasonCode = "BUDGET_MISALIGNMENT",
                DisqualifiedAtUtc = utcNow.AddDays(-7),
                QualificationDecision = QualificationDecision.Disqualified,
                OwnerUserId = adminUserId,
                CreatedAt = utcNow.AddDays(-15),
                ModifiedAt = utcNow.AddDays(-7)
            }, ct);
        }

        await SeedAhlyOpenOpportunitiesAsync(
            context,
            tenantId,
            adminUserId,
            utcNow,
            pipeline,
            stagesByKey,
            account1Id,
            leadConvertedId,
            convertedOppId,
            ct);

        await SeedAhlyClosedAndActivitiesAsync(
            context,
            tenantId,
            adminUserId,
            utcNow,
            pipeline,
            stagesByKey,
            account1Id,
            leadNewId,
            convertedOppId,
            ct);
    }
}
