using CRM.Domain.Entities;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CRM.Infrastructure.Persistence.Seeding;

/// <summary>
/// Idempotent seeder for default tenant-wide CRM governance and currency settings.
/// </summary>
public static class CrmSettingsSeeder
{
    /// <summary>
    /// Idempotently seeds default <see cref="CrmTenantSettings"/> for a tenant.
    /// </summary>
    public static async Task SeedDefaultTenantSettingsAsync(
        CRMDbContext context,
        ILogger? logger,
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        var existing = await context
            .TenantSettings.IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.TenantId == tenantId && !s.IsDeleted, ct);

        if (existing == null)
        {
            logger?.LogInformation(
                "Seeding default CRM tenant settings for tenant {TenantId}...",
                tenantId
            );
            await context.TenantSettings.AddAsync(
                new CrmTenantSettings
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    BaseCurrencyCode = "SAR",
                    DefaultDealCurrencyCode = "SAR",
                    AutoConvertAmountsToBase = true,
                    ShowDualCurrencyBadges = true,
                    StageGateStrictness = "strict",
                    RequireVerifiedPartyOnProposal = true,
                    RequireCloseNotesOnWin = true,
                    DefaultLeadSource = "Inbound",
                    SlaLeadResponseHours = 4,
                    StalledDealThresholdDays = 14,
                    CustomFieldsConfigJson =
                        CrmPipelineSeedCatalog.BuildDefaultGovernanceConfigJson(),
                },
                ct
            );
            await context.SaveChangesAsync(ct);
        }
        else if (string.IsNullOrWhiteSpace(existing.CustomFieldsConfigJson))
        {
            existing.CustomFieldsConfigJson =
                CrmPipelineSeedCatalog.BuildDefaultGovernanceConfigJson();
            await context.SaveChangesAsync(ct);
        }
    }
}
