using Compliance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Compliance.Infrastructure.Persistence.Seeding;

/// <summary>
/// Defines utility methods and parameters for the public component within the identity, billing, or system layers.
/// </summary>
public static class RegulationProfileSeeder
{
    public static async Task EnsureAsync(ComplianceDbContext context, ILogger logger, CancellationToken ct)
    {
        var gdprId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var ccpaId = Guid.Parse("22222222-2222-2222-2222-222222222222");

        if (!await context.RegulationProfiles.AnyAsync(r => r.Code == "GDPR", ct))
        {
            context.RegulationProfiles.Add(new RegulationProfile
            {
                Id = gdprId,
                Code = "GDPR",
                Name = "General Data Protection Regulation",
                Jurisdiction = "EU",
                DsrDeadlineDays = 30,
                DefaultRetentionJson = "{\"UserData\": 365, \"AuditLogs\": 730}",
                ReferenceUrl = "https://gdpr-info.eu/",
                IsActive = true
            });
            logger.LogInformation("Seeded GDPR regulation profile.");
        }

        if (!await context.RegulationProfiles.AnyAsync(r => r.Code == "CCPA", ct))
        {
            context.RegulationProfiles.Add(new RegulationProfile
            {
                Id = ccpaId,
                Code = "CCPA",
                Name = "California Consumer Privacy Act",
                Jurisdiction = "US-CA",
                DsrDeadlineDays = 45,
                DefaultRetentionJson = "{\"UserData\": 365, \"AuditLogs\": 730}",
                ReferenceUrl = "https://oag.ca.gov/privacy/ccpa",
                IsActive = true
            });
            logger.LogInformation("Seeded CCPA regulation profile.");
        }

        await context.SaveChangesAsync(ct);
    }
}
