using Compliance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Compliance.Infrastructure.Persistence.Seeding;

/// <summary>
/// Defines utility methods and parameters for the public component within the identity, billing, or system layers.
/// </summary>
public static class RegulationProfileSeeder
{
    public static async Task EnsureAsync(
        ComplianceDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        var gdprId = Guid.Parse("4a1e948c-d2b3-4f9e-bc48-c89b88cf1425");
        var ccpaId = Guid.Parse("b7e6f835-1d42-4f30-81f9-3d1be5296860");

        if (!await context.RegulationProfiles.AnyAsync(r => r.Code == "GDPR", ct))
        {
            context.RegulationProfiles.Add(
                new RegulationProfile
                {
                    Id = gdprId,
                    Code = "GDPR",
                    Name = "General Data Protection Regulation",
                    Jurisdiction = "EU",
                    DsrDeadlineDays = 30,
                    DefaultRetentionJson = "{\"UserData\": 365, \"AuditLogs\": 730}",
                    ReferenceUrl = "https://gdpr-info.eu/",
                    IsActive = true,
                }
            );
            logger.LogInformation("Seeded GDPR regulation profile.");
        }

        if (!await context.RegulationProfiles.AnyAsync(r => r.Code == "CCPA", ct))
        {
            context.RegulationProfiles.Add(
                new RegulationProfile
                {
                    Id = ccpaId,
                    Code = "CCPA",
                    Name = "California Consumer Privacy Act",
                    Jurisdiction = "US-CA",
                    DsrDeadlineDays = 45,
                    DefaultRetentionJson = "{\"UserData\": 365, \"AuditLogs\": 730}",
                    ReferenceUrl = "https://oag.ca.gov/privacy/ccpa",
                    IsActive = true,
                }
            );
            logger.LogInformation("Seeded CCPA regulation profile.");
        }

        await context.SaveChangesAsync(ct);
    }
}
