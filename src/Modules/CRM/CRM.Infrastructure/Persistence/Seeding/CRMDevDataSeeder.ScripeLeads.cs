using Core.Infrastructure.Architecture;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.Persistence.Seeding;

/// <summary>
/// Five-status commercial B2B lead seed helpers for the sovereign <c>SCRIPE</c> internal tenant
/// under <see cref="CRMDevDataSeeder"/>.
/// </summary>
public partial class CRMDevDataSeeder
{
    private static async Task SeedScripeLeadsAsync(
        CRMDbContext context,
        Guid tenantId,
        Guid adminUserId,
        string currency,
        DateTime utcNow,
        Guid clubAccountId,
        Guid directorContactId,
        Guid leadNewId,
        Guid leadConvertedId,
        Guid convertedOppId,
        CancellationToken ct
    )
    {
        var leads = new[]
        {
            new CrmLead
            {
                Id = leadNewId,
                TenantId = tenantId,
                Title = "Multi-Branch Venue OS Rollout — Cairo Padel Collective",
                CompanyName = "Cairo Padel Collective LLC",
                ContactName = "Youssef El-Barbary",
                FirstName = "Youssef",
                LastName = "El-Barbary",
                Email = "y.barbary@cairopadel.example",
                Phone = "+201011223344",
                EstimatedValue = 360000m,
                Currency = currency,
                Source = "Website",
                Notes =
                    "Inbound pricing inquiry for 14 panoramic padel courts across New Cairo and Sheikh Zayed.",
                Status = LeadStatus.New,
                OwnerUserId = adminUserId,
                CreatedAt = utcNow.AddDays(-1),
                ModifiedAt = utcNow.AddDays(-1),
            },
            new CrmLead
            {
                Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmLead", 2),
                TenantId = tenantId,
                Title = "Enterprise Football Academy Suite — Maadi FC",
                CompanyName = "Maadi Sporting & Youth Academy",
                ContactName = "Heba El-Shazly",
                FirstName = "Heba",
                LastName = "El-Shazly",
                Email = "heba.shazly@maadiacademy.example",
                Phone = "+201022446688",
                EstimatedValue = 480000m,
                Currency = currency,
                Source = "Demo Arena",
                Notes =
                    "Attended SCRIPE Demo Arena walkthrough; evaluating attendance and billing integrations.",
                Status = LeadStatus.Working,
                OwnerUserId = DevSeedConstants.GetScripeCrmSalesRepAdminId(tenantId),
                CreatedAt = utcNow.AddDays(-4),
                ModifiedAt = utcNow.AddDays(-1),
            },
            new CrmLead
            {
                Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmLead", 3),
                TenantId = tenantId,
                Title = "National Federation Padel Booking Network",
                CompanyName = "Egyptian Federation of Padel & Academies",
                ContactName = "Salma Abdel-Aziz",
                FirstName = "Salma",
                LastName = "Abdel-Aziz",
                Email = "salma.aziz@egpadel-fed.example",
                Phone = "+201066778899",
                EstimatedValue = 920000m,
                Currency = currency,
                Source = "Partner Network",
                Notes = "Approved annual IT transformation budget for affiliated clubs.",
                Status = LeadStatus.Qualified,
                QualificationDecision = QualificationDecision.Qualified,
                QualifiedAtUtc = utcNow.AddDays(-3),
                QualifiedByUserId = DevSeedConstants.GetScripeCrmManagerAdminId(tenantId),
                QualificationNotes = "Procurement scope and Q1 deployment window confirmed.",
                OwnerUserId = DevSeedConstants.GetScripeCrmManagerAdminId(tenantId),
                OrganizationPartyId = DevSeedConstants.GetScripeDemoFederationOrgContactId(
                    tenantId
                ),
                PersonPartyId = DevSeedConstants.GetScripeDemoOpsLeadPartyId(tenantId),
                CreatedAt = utcNow.AddDays(-12),
                ModifiedAt = utcNow.AddDays(-3),
            },
            new CrmLead
            {
                Id = leadConvertedId,
                TenantId = tenantId,
                Title = "Nile Sporting Ventures Multi-Site Platform License",
                CompanyName = "Nile Sporting Ventures SAE",
                ContactName = "Khaled El-Masry",
                FirstName = "Khaled",
                LastName = "El-Masry",
                Email = "khaled.masry@nilesports-ventures.example",
                Phone = "+201022334455",
                EstimatedValue = 650000m,
                Currency = currency,
                Source = "Executive Referral",
                Status = LeadStatus.Converted,
                ConvertedAccountId = clubAccountId,
                ConvertedContactId = directorContactId,
                ConvertedOpportunityId = convertedOppId,
                QualificationDecision = QualificationDecision.Qualified,
                QualifiedAtUtc = utcNow.AddDays(-15),
                QualifiedByUserId = adminUserId,
                QualificationNotes = "Converted into enterprise multi-site deal.",
                OwnerUserId = adminUserId,
                OrganizationPartyId = DevSeedConstants.GetScripeDemoClubOrgContactId(tenantId),
                PersonPartyId = DevSeedConstants.GetScripeDemoDirectorPartyId(tenantId),
                CreatedAt = utcNow.AddDays(-21),
                ModifiedAt = utcNow.AddDays(-15),
            },
            new CrmLead
            {
                Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmLead", 5),
                TenantId = tenantId,
                Title = "Single-Court Neighborhood Gym Inquiry",
                CompanyName = "Zamalek Corner Fitness",
                ContactName = "Tarek Mansour",
                FirstName = "Tarek",
                LastName = "Mansour",
                Email = "tarek@cornerfit.example",
                Phone = "+201099112233",
                EstimatedValue = 24000m,
                Currency = currency,
                Source = "Website",
                Status = LeadStatus.Disqualified,
                DisqualificationReason =
                    "Requires standalone POS hardware only; multi-tenant sports OS scope not needed.",
                DisqualificationReasonCode = "SCOPE_MISMATCH",
                DisqualifiedAtUtc = utcNow.AddDays(-6),
                QualificationDecision = QualificationDecision.Disqualified,
                OwnerUserId = DevSeedConstants.GetScripeCrmSalesRepAdminId(tenantId),
                CreatedAt = utcNow.AddDays(-14),
                ModifiedAt = utcNow.AddDays(-6),
            },
        };

        foreach (var lead in leads)
        {
            if (await context.Leads.IgnoreQueryFilters().AnyAsync(l => l.Id == lead.Id, ct))
            {
                continue;
            }

            await context.Leads.AddAsync(lead, ct);
        }
    }
}
