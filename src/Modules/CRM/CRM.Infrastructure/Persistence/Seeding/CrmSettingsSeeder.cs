using Core.Domain.ReferenceData;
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
    private const string DefaultCommercialCurrencyCode = "SAR";

    /// <summary>
    /// Idempotently seeds default <see cref="CrmTenantSettings"/> for a tenant.
    /// </summary>
    /// <param name="context">The CRM database context.</param>
    /// <param name="logger">Optional diagnostic logger.</param>
    /// <param name="tenantId">Target tenant identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task representing the asynchronous seeding operation.</returns>
    public static Task SeedDefaultTenantSettingsAsync(
        CRMDbContext context,
        ILogger? logger,
        Guid tenantId,
        CancellationToken ct = default
    ) => SeedDefaultTenantSettingsAsync(context, logger, tenantId, defaultCurrencyCode: null, ct);

    /// <summary>
    /// Idempotently seeds default <see cref="CrmTenantSettings"/> for a tenant using an explicit
    /// default currency code when provided.
    /// </summary>
    /// <param name="context">The CRM database context.</param>
    /// <param name="logger">Optional diagnostic logger.</param>
    /// <param name="tenantId">Target tenant identifier.</param>
    /// <param name="defaultCurrencyCode">Optional ISO 4217 base and deal currency code override.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task representing the asynchronous seeding operation.</returns>
    public static Task SeedDefaultTenantSettingsAsync(
        CRMDbContext context,
        ILogger? logger,
        Guid tenantId,
        string? defaultCurrencyCode,
        CancellationToken ct = default
    )
    {
        IReadOnlyDictionary<Guid, string>? currencyMap = string.IsNullOrWhiteSpace(
            defaultCurrencyCode
        )
            ? null
            : new Dictionary<Guid, string>
            {
                [tenantId] = defaultCurrencyCode.Trim().ToUpperInvariant(),
            };
        return SeedDefaultTenantSettingsBatchAsync(context, logger, [tenantId], currencyMap, ct);
    }

    /// <summary>
    /// Batch-idempotently seeds default <see cref="CrmTenantSettings"/> for a page of tenants.
    /// </summary>
    /// <param name="context">The CRM database context.</param>
    /// <param name="logger">Optional diagnostic logger.</param>
    /// <param name="tenantIds">Tenant identifiers in the current backfill batch.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task representing the asynchronous seeding operation.</returns>
    public static Task SeedDefaultTenantSettingsBatchAsync(
        CRMDbContext context,
        ILogger? logger,
        IReadOnlyList<Guid> tenantIds,
        CancellationToken ct = default
    ) =>
        SeedDefaultTenantSettingsBatchAsync(
            context,
            logger,
            tenantIds,
            defaultCurrencyByTenant: null,
            ct
        );

    /// <summary>
    /// Batch-idempotently seeds default <see cref="CrmTenantSettings"/> for a page of tenants
    /// using resolved tenant-to-currency mappings.
    /// </summary>
    /// <param name="context">The CRM database context.</param>
    /// <param name="logger">Optional diagnostic logger.</param>
    /// <param name="tenantIds">Tenant identifiers in the current backfill batch.</param>
    /// <param name="defaultCurrencyByTenant">Optional lookup mapping tenant IDs to ISO 4217 currency codes.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task representing the asynchronous seeding operation.</returns>
    public static Task SeedDefaultTenantSettingsBatchAsync(
        CRMDbContext context,
        ILogger? logger,
        IReadOnlyList<Guid> tenantIds,
        IReadOnlyDictionary<Guid, string>? defaultCurrencyByTenant,
        CancellationToken ct = default
    ) =>
        SeedDefaultTenantSettingsBatchAsync(
            context,
            logger,
            tenantIds,
            defaultCurrencyByTenant,
            internalTenantIds: null,
            ct
        );

    /// <summary>
    /// Batch-idempotently seeds default <see cref="CrmTenantSettings"/> for a page of tenants
    /// using resolved tenant-to-currency mappings. Upgrades legacy unconfigured <c>SAR</c> defaults
    /// on internal workspaces to the resolved regional currency (such as <c>EGP</c>) without
    /// overwriting customized operator settings or any commercial customer tenant configuration.
    /// </summary>
    /// <param name="context">The CRM database context.</param>
    /// <param name="logger">Optional diagnostic logger.</param>
    /// <param name="tenantIds">Tenant identifiers in the current backfill batch.</param>
    /// <param name="defaultCurrencyByTenant">Optional lookup mapping tenant IDs to ISO 4217 currency codes.</param>
    /// <param name="internalTenantIds">Optional set of internal workspace identifiers.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task representing the asynchronous seeding operation.</returns>
    public static async Task SeedDefaultTenantSettingsBatchAsync(
        CRMDbContext context,
        ILogger? logger,
        IReadOnlyList<Guid> tenantIds,
        IReadOnlyDictionary<Guid, string>? defaultCurrencyByTenant,
        IReadOnlySet<Guid>? internalTenantIds,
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
                .Where(s =>
                    s.TenantId.HasValue && chunkIds.Contains(s.TenantId.Value) && !s.IsDeleted
                )
                .ToDictionaryAsync(s => s.TenantId!.Value, ct);

            var changed = false;
            foreach (var tenantId in chunkIds)
            {
                var isInternal = internalTenantIds?.Contains(tenantId) == true;
                var resolvedCurrency = ResolveTenantDefaultCurrency(
                    tenantId,
                    defaultCurrencyByTenant,
                    isInternal
                );

                if (!existingByTenant.TryGetValue(tenantId, out var existing))
                {
                    logger?.LogInformation(
                        "Seeding default CRM tenant settings for tenant {TenantId} (Currency={Currency})...",
                        tenantId,
                        resolvedCurrency
                    );
                    await context.TenantSettings.AddAsync(
                        new CrmTenantSettings
                        {
                            Id = Guid.NewGuid(),
                            TenantId = tenantId,
                            BaseCurrencyCode = resolvedCurrency,
                            DefaultDealCurrencyCode = resolvedCurrency,
                            AutoConvertAmountsToBase = true,
                            ShowDualCurrencyBadges = true,
                            StageGateStrictness = "strict",
                            RequireVerifiedContactOnProposal = true,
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
                else
                {
                    var rowUpdated = false;
                    if (string.IsNullOrWhiteSpace(existing.CustomFieldsConfigJson))
                    {
                        existing.CustomFieldsConfigJson =
                            CrmPipelineSeedCatalog.BuildDefaultGovernanceConfigJson();
                        rowUpdated = true;
                    }

                    if (isInternal)
                    {
                        if (
                            string.IsNullOrWhiteSpace(existing.BaseCurrencyCode)
                            || string.Equals(
                                existing.BaseCurrencyCode,
                                DefaultCommercialCurrencyCode,
                                StringComparison.OrdinalIgnoreCase
                            )
                        )
                        {
                            existing.BaseCurrencyCode = resolvedCurrency;
                            rowUpdated = true;
                        }

                        if (
                            string.IsNullOrWhiteSpace(existing.DefaultDealCurrencyCode)
                            || string.Equals(
                                existing.DefaultDealCurrencyCode,
                                DefaultCommercialCurrencyCode,
                                StringComparison.OrdinalIgnoreCase
                            )
                        )
                        {
                            existing.DefaultDealCurrencyCode = resolvedCurrency;
                            rowUpdated = true;
                        }
                    }

                    if (rowUpdated)
                    {
                        existing.AdvanceRowVersion();
                        changed = true;
                    }
                }
            }

            if (changed)
            {
                await context.SaveChangesAsync(ct);
            }
        }
    }

    private static string ResolveTenantDefaultCurrency(
        Guid tenantId,
        IReadOnlyDictionary<Guid, string>? defaultCurrencyByTenant,
        bool isInternal
    )
    {
        if (
            defaultCurrencyByTenant != null
            && defaultCurrencyByTenant.TryGetValue(tenantId, out var mapped)
            && !string.IsNullOrWhiteSpace(mapped)
        )
        {
            return mapped.Trim().ToUpperInvariant();
        }

        return isInternal
            ? InternalTenantConstants.ScripeCurrencyCode
            : DefaultCommercialCurrencyCode;
    }
}
