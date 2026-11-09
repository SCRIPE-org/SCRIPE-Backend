using Compliance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Compliance.Infrastructure.Persistence.Seeding;

/// <summary>
/// Defines utility methods and parameters for the public component within the identity, billing, or system layers.
/// </summary>
public static class RetentionPolicySeeder
{
    public static async Task EnsureAsync(
        ComplianceDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        var gdprProfile = await context.RegulationProfiles.FirstOrDefaultAsync(
            r => r.Code == "GDPR",
            ct
        );
        var gdprId = gdprProfile?.Id ?? Guid.Parse("4a1e948c-d2b3-4f9e-bc48-c89b88cf1425");

        // Seed Default Retention Policies as system templates (TenantId = null, the
        // codebase-wide convention for global/all-tenant visibility — see
        // BaseDbContext.ApplyTenantFilters). IgnoreQueryFilters() so this guard finds
        // already-seeded rows even when running with no ambient tenant context.
        var alreadySeeded = await context
            .RetentionPolicies.IgnoreQueryFilters()
            .AnyAsync(r => r.TenantId == null, ct);

        if (!alreadySeeded)
        {
            context.RetentionPolicies.AddRange(
                new RetentionPolicy
                {
                    TenantId = null,
                    RegulationProfileId = gdprId,
                    Category = Compliance.Domain.Enums.RetentionCategory.UserProfile,
                    Name = "User Account Data",
                    Description = "Retention for active user profiles.",
                    RetentionDays = 365,
                    ExpiryAction = "Delete",
                },
                new RetentionPolicy
                {
                    TenantId = null,
                    RegulationProfileId = gdprId,
                    Category = Compliance.Domain.Enums.RetentionCategory.AuditLogs,
                    Name = "System Audit Logs",
                    Description = "Security and mutation logs.",
                    RetentionDays = 730,
                    ExpiryAction = "Anonymize",
                },
                new RetentionPolicy
                {
                    TenantId = null,
                    RegulationProfileId = gdprId,
                    Category = Compliance.Domain.Enums.RetentionCategory.Invoices,
                    Name = "Financial Records",
                    Description = "Invoices and transaction history.",
                    RetentionDays = 2555,
                    ExpiryAction = "Anonymize",
                }
            );
            logger.LogInformation("Seeded default retention policies.");
            await context.SaveChangesAsync(ct);
        }
    }
}
