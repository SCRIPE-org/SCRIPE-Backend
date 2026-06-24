using Compliance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Compliance.Infrastructure.Persistence.Seeding;

/// <summary>
/// Defines utility methods and parameters for the public component within the identity, billing, or system layers.
/// </summary>
public static class ConsentPurposeSeeder
{
    public static async Task EnsureAsync(ComplianceDbContext context, ILogger logger, CancellationToken ct)
    {
        if (!await context.ConsentPurposes.AnyAsync(ct))
        {
            var dbGdpr = await context.RegulationProfiles.FirstOrDefaultAsync(r => r.Code == "GDPR", ct);
            if (dbGdpr != null)
            {
                context.ConsentPurposes.AddRange(
                    new ConsentPurpose { RegulationProfileId = dbGdpr.Id, Key = "essential", Name = "Essential Services", Description = "Required for the platform to function.", LegalBasis = "contract", IsRequired = true, SortOrder = 1 },
                    new ConsentPurpose { RegulationProfileId = dbGdpr.Id, Key = "marketing", Name = "Marketing Communications", Description = "Allows us to send you promotional emails.", LegalBasis = "consent", IsRequired = false, SortOrder = 2 },
                    new ConsentPurpose { RegulationProfileId = dbGdpr.Id, Key = "analytics", Name = "Data Analytics", Description = "Helps us improve the platform by analyzing usage.", LegalBasis = "consent", IsRequired = false, SortOrder = 3 }
                );
                logger.LogInformation("Seeded GDPR consent purposes.");
                await context.SaveChangesAsync(ct);
            }
        }
    }
}
