using Core.Infrastructure.Architecture;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.Persistence.Seeding;

/// <summary>
/// Al-Ahly demo tenant lead seeding helpers for <see cref="CRMDevDataSeeder"/>.
/// </summary>
public partial class CRMDevDataSeeder
{
    private static async Task SeedAhlyLeadsAsync(
        CRMDbContext context,
        Guid tenantId,
        Guid adminUserId,
        DateTime utcNow,
        Guid account1Id,
        Guid contact1Id,
        Guid leadNewId,
        Guid leadConvertedId,
        Guid convertedOppId,
        CancellationToken ct
    )
    {
        if (!await context.Leads.IgnoreQueryFilters().AnyAsync(l => l.Id == leadNewId, ct))
        {
            await context.Leads.AddAsync(
                new CrmLead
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
                    ModifiedAt = utcNow.AddDays(-2),
                },
                ct
            );
        }

        var leadWorkingId = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmLead", 2);
        if (!await context.Leads.IgnoreQueryFilters().AnyAsync(l => l.Id == leadWorkingId, ct))
        {
            await context.Leads.AddAsync(
                new CrmLead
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
                    ModifiedAt = utcNow.AddDays(-1),
                },
                ct
            );
        }

        var leadQualifiedId = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmLead", 3);
        if (!await context.Leads.IgnoreQueryFilters().AnyAsync(l => l.Id == leadQualifiedId, ct))
        {
            await context.Leads.AddAsync(
                new CrmLead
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
                    ModifiedAt = utcNow.AddDays(-3),
                },
                ct
            );
        }

        if (!await context.Leads.IgnoreQueryFilters().AnyAsync(l => l.Id == leadConvertedId, ct))
        {
            await context.Leads.AddAsync(
                new CrmLead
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
                    PersonPartyId = DevSeedConstants.CoachTarekContactId,
                    CreatedAt = utcNow.AddDays(-20),
                    ModifiedAt = utcNow.AddDays(-14),
                },
                ct
            );
        }

        var leadDisqualifiedId = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmLead", 5);
        if (!await context.Leads.IgnoreQueryFilters().AnyAsync(l => l.Id == leadDisqualifiedId, ct))
        {
            await context.Leads.AddAsync(
                new CrmLead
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
                    DisqualificationReason =
                        "Budget below minimum enterprise threshold and weekend availability fully booked.",
                    DisqualificationReasonCode = "BUDGET_MISALIGNMENT",
                    DisqualifiedAtUtc = utcNow.AddDays(-7),
                    QualificationDecision = QualificationDecision.Disqualified,
                    OwnerUserId = adminUserId,
                    CreatedAt = utcNow.AddDays(-15),
                    ModifiedAt = utcNow.AddDays(-7),
                },
                ct
            );
        }
    }
}
