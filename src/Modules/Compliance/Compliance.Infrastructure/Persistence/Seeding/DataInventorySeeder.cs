using Compliance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Compliance.Infrastructure.Persistence.Seeding;

/// <summary>
/// Defines utility methods and parameters for the public component within the identity, billing, or system layers.
/// </summary>
public static class DataInventorySeeder
{
    public static async Task EnsureAsync(
        ComplianceDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        if (!await context.DataInventoryItems.AnyAsync(ct))
        {
            context.DataInventoryItems.AddRange(
                new DataInventoryItem
                {
                    ModuleName = "Identity",
                    EntityName = "CustomerAccount",
                    FieldName = "Email",
                    DataCategory = "Contact",
                    IsAnonymizedOnErasure = true,
                    IsIncludedInExport = true,
                    LegalBasis = "Contract",
                },
                new DataInventoryItem
                {
                    ModuleName = "Identity",
                    EntityName = "CustomerAccount",
                    FieldName = "FullName",
                    DataCategory = "Profile",
                    IsAnonymizedOnErasure = true,
                    IsIncludedInExport = true,
                    LegalBasis = "Contract",
                },
                new DataInventoryItem
                {
                    ModuleName = "Identity",
                    EntityName = "CustomerAccount",
                    FieldName = "PasswordHash",
                    DataCategory = "Security",
                    IsAnonymizedOnErasure = false,
                    IsIncludedInExport = false,
                    LegalBasis = "LegalObligation",
                },
                new DataInventoryItem
                {
                    ModuleName = "Identity",
                    EntityName = "CustomerAccount",
                    FieldName = "PhoneNumber",
                    DataCategory = "Contact",
                    IsAnonymizedOnErasure = true,
                    IsIncludedInExport = true,
                    LegalBasis = "Consent",
                },
                new DataInventoryItem
                {
                    ModuleName = "Billing",
                    EntityName = "Invoice",
                    FieldName = "BillingAddress",
                    DataCategory = "Financial",
                    IsAnonymizedOnErasure = false,
                    IsIncludedInExport = true,
                    LegalBasis = "LegalObligation",
                }
            );
            logger.LogInformation("Seeded data inventory map.");
            await context.SaveChangesAsync(ct);
        }
    }
}
