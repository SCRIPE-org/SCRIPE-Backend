using Compliance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Compliance.Infrastructure.Persistence.Seeding;

/// <summary>
/// Defines utility methods and parameters for the public component within the identity, billing, or system layers.
/// </summary>
public static class RetentionPolicySeeder
{
    public static async Task EnsureAsync(ComplianceDbContext context, ILogger logger, CancellationToken ct)
    {
        var gdprId = Guid.Parse("11111111-1111-1111-1111-111111111111");

        // Seed Default Retention Policies (Tenant = Guid.Empty to act as system templates)
        if (!await context.RetentionPolicies.AnyAsync(r => r.TenantId == Guid.Empty, ct))
        {
            context.RetentionPolicies.AddRange(
                new RetentionPolicy { TenantId = Guid.Empty, RegulationProfileId = gdprId, Category = Compliance.Domain.Enums.RetentionCategory.UserProfile, Name = "User Account Data", Description = "Retention for active user profiles.", RetentionDays = 365, ExpiryAction = "Delete" },
                new RetentionPolicy { TenantId = Guid.Empty, RegulationProfileId = gdprId, Category = Compliance.Domain.Enums.RetentionCategory.AuditLogs, Name = "System Audit Logs", Description = "Security and mutation logs.", RetentionDays = 730, ExpiryAction = "Anonymize" },
                new RetentionPolicy { TenantId = Guid.Empty, RegulationProfileId = gdprId, Category = Compliance.Domain.Enums.RetentionCategory.Invoices, Name = "Financial Records", Description = "Invoices and transaction history.", RetentionDays = 2555, ExpiryAction = "Anonymize" }
            );
            logger.LogInformation("Seeded default retention policies.");
            await context.SaveChangesAsync(ct);
        }
    }
}
