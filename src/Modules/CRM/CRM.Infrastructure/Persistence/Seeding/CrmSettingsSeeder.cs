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
    public static Task SeedDefaultTenantSettingsAsync(
        CRMDbContext context,
        ILogger? logger,
        Guid tenantId,
        CancellationToken ct = default
    ) => SeedDefaultTenantSettingsBatchAsync(context, logger, [tenantId], ct);

    /// <summary>
    /// Batch-idempotently seeds default <see cref="CrmTenantSettings"/> for a page of tenants.
    /// </summary>
    public static async Task SeedDefaultTenantSettingsBatchAsync(
        CRMDbContext context,
        ILogger? logger,
        IReadOnlyList<Guid> tenantIds,
        CancellationToken ct = default
    )
    {
        if (tenantIds.Count == 0)
        {
            return;
        }

        foreach (var chunk in tenantIds.Chunk(200))
        {
            var chunkIds = chunk.Distinct().ToArray();
            var existingByTenant = await context
                .TenantSettings.IgnoreQueryFilters()
                .Where(s => s.TenantId.HasValue && chunkIds.Contains(s.TenantId.Value) && !s.IsDeleted)
                .ToDictionaryAsync(s => s.TenantId!.Value, ct);

            var changed = false;
            foreach (var tenantId in chunkIds)
            {
                if (!existingByTenant.TryGetValue(tenantId, out var existing))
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
                    changed = true;
                }
                else if (string.IsNullOrWhiteSpace(existing.CustomFieldsConfigJson))
                {
                    existing.CustomFieldsConfigJson =
                        CrmPipelineSeedCatalog.BuildDefaultGovernanceConfigJson();
                    changed = true;
                }
            }

            if (changed)
            {
                await context.SaveChangesAsync(ct);
            }
        }
    }
}
