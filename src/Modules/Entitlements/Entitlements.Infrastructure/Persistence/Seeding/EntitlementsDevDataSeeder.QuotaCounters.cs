using Core.Application.Abstractions;
using Core.Domain.Enums;
using Core.Infrastructure.Architecture;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Services;
using Entitlements.Domain.Entities;
using Entitlements.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.Persistence.Seeding;

/// <summary>
/// QuotaCounter provisioning helpers for <see cref="EntitlementsDevDataSeeder"/>.
/// Synchronizes active development tenant <see cref="QuotaCounter"/> limits from merged
/// Edition features + active non-deleted overrides without overwriting live Used/Reserved usage.
/// </summary>
public partial class EntitlementsDevDataSeeder
{
    private static async Task SeedDevQuotaCountersAsync(
        EntitlementsDbContext context,
        IServiceProvider serviceProvider,
        ILogger logger,
        CancellationToken ct
    )
    {
        var devTenantIds = DevSeedConstants.AllTenantIds;
        var allFeatures = await context
            .Features.IgnoreQueryFilters()
            .Where(f => !f.IsDeleted)
            .AsNoTracking()
            .ToListAsync(ct);

        var featureNamesById = allFeatures
            .Where(f => !string.IsNullOrEmpty(f.Name))
            .ToDictionary(f => f.Id, f => f.Name);

        var devSubscriptions = await context
            .TenantSubscriptions.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s =>
                devTenantIds.Contains(s.TenantId)
                && !s.IsDeleted
                && (
                    s.Status == SubscriptionStatus.Active
                    || s.Status == SubscriptionStatus.Trialing
                )
            )
            .Include(s => s.Edition)
            .ThenInclude(e => e!.Features)
            .ThenInclude(ef => ef.Feature)
            .ToListAsync(ct);

        var devOverrides = await context
            .TenantFeatureOverrides.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(o => devTenantIds.Contains(o.TenantId) && !o.IsDeleted && o.IsActive)
            .Include(o => o.Feature)
            .ToListAsync(ct);

        var quotaProvisioner = serviceProvider.GetService<IQuotaCounterProvisioner>();
        var hierarchyService = serviceProvider.GetService<ITenantHierarchyService>();
        var featureCache = serviceProvider.GetService<IFeatureCache>();

        foreach (var tenantId in devTenantIds)
        {
            var editions = devSubscriptions
                .Where(s => s.TenantId == tenantId && s.Edition is not null)
                .Select(s => s.Edition!)
                .ToList();

            if (editions.Count == 0)
                continue;

            var tenantOverrides = devOverrides.Where(o => o.TenantId == tenantId).ToList();
            var effectiveFeatures = EffectiveFeatureMapBuilder.BuildFromEditions(
                editions,
                tenantOverrides,
                featureNamesById,
                allFeatures: allFeatures
            );

            var parentTenantId = hierarchyService is not null
                ? await hierarchyService.GetParentTenantIdAsync(tenantId, ct)
                : null;

            if (quotaProvisioner is not null)
            {
                await quotaProvisioner.ProvisionAsync(
                    tenantId,
                    effectiveFeatures,
                    parentTenantId,
                    ct
                );
            }
            else
            {
                await UpsertDevQuotaCountersDirectAsync(context, tenantId, effectiveFeatures, ct);
            }

            featureCache?.InvalidateTenant(tenantId);
        }

        logger.LogInformation(
            "Synchronized QuotaCounters for {Count} dev tenants (Edition + Overrides).",
            devTenantIds.Count
        );
    }

    private static async Task UpsertDevQuotaCountersDirectAsync(
        EntitlementsDbContext context,
        Guid tenantId,
        IReadOnlyDictionary<string, string> effectiveFeatures,
        CancellationToken ct
    )
    {
        var existingCounters = await context
            .QuotaCounters.IgnoreQueryFilters()
            .Where(c => c.TenantId == tenantId)
            .ToListAsync(ct);

        var hasChanges = false;

        foreach (var (featureName, resourceType) in QuotaCounterProvisioner.QuotaFeatureMap)
        {
            if (
                !effectiveFeatures.TryGetValue(featureName, out var valueStr)
                || !int.TryParse(valueStr, out var max)
            )
            {
                continue;
            }

            var existing = existingCounters.FirstOrDefault(c =>
                c.ResourceType.Equals(resourceType, StringComparison.OrdinalIgnoreCase)
            );

            if (existing is null)
            {
                await context.QuotaCounters.AddAsync(
                    new QuotaCounter
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId,
                        ResourceType = resourceType,
                        Max = max,
                        Used = 0,
                        Reserved = 0,
                        PoolRootTenantId = null,
                        PoolMax = -1,
                    },
                    ct
                );
                hasChanges = true;
            }
            else if (existing.Max != max || existing.IsDeleted)
            {
                existing.Max = max;
                existing.IsDeleted = false;
                existing.DeletedAt = null;
                hasChanges = true;
            }
        }

        if (hasChanges)
            await context.SaveChangesAsync(ct);
    }
}
