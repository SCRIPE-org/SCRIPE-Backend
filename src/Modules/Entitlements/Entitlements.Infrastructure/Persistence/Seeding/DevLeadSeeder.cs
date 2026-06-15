using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.Persistence.Seeding;

/// <summary>
/// Development-only seeder that inserts 12 realistic sample leads into the CRM pipeline.
///
/// Safe to run multiple times — deduplication is by email. Leads that already exist
/// (matched by Email) are skipped so repeated seeding does not duplicate records.
///
/// Call this only when SeedDatabase:IncludeDevData is true (dev environment).
/// </summary>
public static class DevLeadSeeder
{
    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var leadRepo = scope.ServiceProvider.GetRequiredService<IPlatformLeadRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IEntitlementsUnitOfWork>();
        var loggerFactory = scope.ServiceProvider.GetRequiredService<ILoggerFactory>();
        var logger = loggerFactory.CreateLogger("DevLeadSeeder");

        var seedLeads = BuildSeedLeads();
        int created = 0;

        foreach (var proto in seedLeads)
        {
            var existing = await leadRepo.FindDuplicateAsync(proto.Email, proto.CompanyName, withinHours: 24 * 365 * 10);
            if (existing is not null)
                continue;

            await leadRepo.AddAsync(proto);
            created++;
        }

        if (created > 0)
        {
            await unitOfWork.SaveChangesAsync();
            logger.LogInformation("DevLeadSeeder: inserted {Count} sample leads.", created);
        }
        else
        {
            logger.LogInformation("DevLeadSeeder: all sample leads already present, skipped.");
        }
    }

    private static List<PlatformLead> BuildSeedLeads()
    {
        var now = DateTime.UtcNow;

        return new List<PlatformLead>
        {
            // ── New leads ──
            new()
            {
                Id = Guid.NewGuid(),
                CompanyName = "Nile Logistics Group",
                ContactName = "Amira Farouk",
                Email = "amira.farouk@nilelogistics.io",
                Phone = "+20 100 123 4567",
                EditionKey = "erp_ultimate",
                Message = "We are a fleet management company looking to replace our legacy ERP. We need multi-depot support and real-time driver tracking.",
                Status = LeadStatus.New,
                Source = LeadSource.Website,
                BusinessType = "erp",
                TeamSize = "51-200",
                PrimaryPriority = "automation",
                RequestedAt = now.AddDays(-2),
                UpdatedAt = now.AddDays(-2),
                IsActive = true,
            },
            new()
            {
                Id = Guid.NewGuid(),
                CompanyName = "Meridian Healthcare Systems",
                ContactName = "Dr. Khalid Al-Mansouri",
                Email = "k.almansouri@meridian-health.sa",
                Phone = "+966 50 987 6543",
                EditionKey = "healthcare_enterprise",
                Message = "Looking for a HIPAA-compliant platform for our 6-clinic network in the Eastern Province. Patient records, billing, and staff scheduling are the top priorities.",
                Status = LeadStatus.New,
                Source = LeadSource.Website,
                BusinessType = "healthcare",
                TeamSize = "51-200",
                PrimaryPriority = "compliance",
                RequestedAt = now.AddDays(-1),
                UpdatedAt = now.AddDays(-1),
                IsActive = true,
            },
            new()
            {
                Id = Guid.NewGuid(),
                CompanyName = "Strata Consulting LLC",
                ContactName = "Zara Holt",
                Email = "z.holt@strataconsulting.com",
                EditionKey = "standard",
                Message = "Small consultancy, 18 people. Need project management and invoicing.",
                Status = LeadStatus.New,
                Source = LeadSource.Website,
                BusinessType = "general",
                TeamSize = "11-50",
                PrimaryPriority = "analytics",
                RequestedAt = now.AddHours(-6),
                UpdatedAt = now.AddHours(-6),
                IsActive = true,
            },

            // ── Contacted leads ──
            new()
            {
                Id = Guid.NewGuid(),
                CompanyName = "TechNile Software",
                ContactName = "Mostafa Ragab",
                Email = "mostafa.ragab@technile.dev",
                Phone = "+20 112 555 0099",
                EditionKey = "erp_professional",
                Notes = "Called 2024-01-15 — interested but evaluating two other vendors. Follow up end of month.",
                Status = LeadStatus.Contacted,
                Source = LeadSource.Website,
                BusinessType = "erp",
                TeamSize = "11-50",
                PrimaryPriority = "integration",
                RequestedAt = now.AddDays(-8),
                UpdatedAt = now.AddDays(-3),
                IsActive = true,
            },
            new()
            {
                Id = Guid.NewGuid(),
                CompanyName = "Gulf Retail Partners",
                ContactName = "Hind Al-Bahrani",
                Email = "hind.b@gulfretail.ae",
                Phone = "+971 55 234 5678",
                EditionKey = "enterprise",
                Notes = "Demo scheduled for next Tuesday. Decision-maker confirmed.",
                Status = LeadStatus.Contacted,
                Source = LeadSource.Admin,
                BusinessType = "general",
                TeamSize = "51-200",
                PrimaryPriority = "scalability",
                RequestedAt = now.AddDays(-5),
                UpdatedAt = now.AddDays(-1),
                IsActive = true,
            },

            // ── Qualified leads ──
            new()
            {
                Id = Guid.NewGuid(),
                CompanyName = "Vertex Financial Advisory",
                ContactName = "Sherif Tawfik",
                Email = "s.tawfik@vertexfa.com",
                Phone = "+20 100 888 2211",
                EditionKey = "enterprise",
                Notes = "Qualified after 30-min discovery call. Budget approved Q1. Needs custom SLA addendum.",
                Status = LeadStatus.Qualified,
                Source = LeadSource.Website,
                BusinessType = "general",
                TeamSize = "51-200",
                PrimaryPriority = "security",
                RequestedAt = now.AddDays(-14),
                UpdatedAt = now.AddDays(-4),
                IsActive = true,
            },
            new()
            {
                Id = Guid.NewGuid(),
                CompanyName = "Al-Hayat Medical Group",
                ContactName = "Dr. Sara Osman",
                Email = "sara.osman@alhayat-medical.com",
                Phone = "+966 55 777 1234",
                EditionKey = "healthcare_ultimate",
                Notes = "Qualified. 3 hospitals, 850 staff. Wants on-prem deployment option, discussing hybrid cloud.",
                Status = LeadStatus.Qualified,
                Source = LeadSource.Website,
                BusinessType = "healthcare",
                TeamSize = "200+",
                PrimaryPriority = "compliance",
                RequestedAt = now.AddDays(-20),
                UpdatedAt = now.AddDays(-7),
                IsActive = true,
            },
            new()
            {
                Id = Guid.NewGuid(),
                CompanyName = "Ironwave Manufacturing",
                ContactName = "Omar Saleh",
                Email = "omar.saleh@ironwave.eg",
                EditionKey = "erp_enterprise",
                Notes = "Qualified. Production line tracking + HR. Very responsive. Budget sign-off next week.",
                Status = LeadStatus.Qualified,
                Source = LeadSource.Admin,
                BusinessType = "erp",
                TeamSize = "200+",
                PrimaryPriority = "automation",
                RequestedAt = now.AddDays(-12),
                UpdatedAt = now.AddDays(-2),
                IsActive = true,
            },

            // ── Converted leads ──
            new()
            {
                Id = Guid.NewGuid(),
                CompanyName = "Amber Digital Agency",
                ContactName = "Nadia Rashid",
                Email = "nadia@amberdigital.co",
                Phone = "+20 122 334 4556",
                EditionKey = "professional",
                Status = LeadStatus.Converted,
                Source = LeadSource.Website,
                BusinessType = "general",
                TeamSize = "11-50",
                PrimaryPriority = "collaboration",
                RequestedAt = now.AddDays(-30),
                UpdatedAt = now.AddDays(-25),
                ConvertedAt = now.AddDays(-25),
                IsActive = true,
            },
            new()
            {
                Id = Guid.NewGuid(),
                CompanyName = "Crestline Properties",
                ContactName = "Fahad Al-Zayed",
                Email = "fahad.alzayed@crestline.sa",
                Phone = "+966 56 100 7788",
                EditionKey = "erp_professional",
                Status = LeadStatus.Converted,
                Source = LeadSource.Website,
                BusinessType = "erp",
                TeamSize = "51-200",
                PrimaryPriority = "automation",
                RequestedAt = now.AddDays(-45),
                UpdatedAt = now.AddDays(-40),
                ConvertedAt = now.AddDays(-40),
                IsActive = true,
            },

            // ── Closed leads ──
            new()
            {
                Id = Guid.NewGuid(),
                CompanyName = "PeakSync Solutions",
                ContactName = "Tariq Mahmoud",
                Email = "tariq@peaksync.io",
                EditionKey = "standard",
                Notes = "Closed — went with a competitor on price. Left door open for next FY.",
                Status = LeadStatus.Closed,
                Source = LeadSource.Website,
                BusinessType = "general",
                TeamSize = "2-10",
                PrimaryPriority = "analytics",
                RequestedAt = now.AddDays(-60),
                UpdatedAt = now.AddDays(-55),
                IsActive = false,
                IsDeleted = true,
                DeletedAt = now.AddDays(-55),
            },
            new()
            {
                Id = Guid.NewGuid(),
                CompanyName = "Horizon Pharma",
                ContactName = "Rania Ismail",
                Email = "r.ismail@horizonpharma.com",
                Phone = "+20 111 000 5544",
                EditionKey = "healthcare_standard",
                Notes = "Closed — regulatory requirements not yet met on their end. Revisit in 6 months.",
                Status = LeadStatus.Closed,
                Source = LeadSource.Admin,
                BusinessType = "healthcare",
                TeamSize = "51-200",
                PrimaryPriority = "compliance",
                RequestedAt = now.AddDays(-50),
                UpdatedAt = now.AddDays(-48),
                IsActive = false,
                IsDeleted = true,
                DeletedAt = now.AddDays(-48),
            },
        };
    }
}
