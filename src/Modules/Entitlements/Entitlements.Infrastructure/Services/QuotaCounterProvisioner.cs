
using Core.Application.Abstractions;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.Services;

/// <summary>
/// Provisions QuotaCounter rows when a subscription is assigned or changed.
/// Reads edition features (MaxAdmins, TotalAdminPool, AdminPoolMode, etc.)
/// and upserts QuotaCounter rows with the correct Max, PoolRootTenantId, and PoolMax.
/// </summary>
public sealed class QuotaCounterProvisioner : IQuotaCounterProvisioner
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<QuotaCounterProvisioner> _logger;

    // Mapping: Feature name → ResourceType in QuotaCounter
    // IMPORTANT: Feature names MUST match FeatureSeeder.cs exactly
    // IMPORTANT: ResourceType values MUST be lowercase to match Identity module's
    //            OnResourceCreatedAsync("admin"), GetPoolStatusAsync("admin"), etc.
    private static readonly Dictionary<string, string> QuotaFeatureMap = new()
    {
        ["Identity.Admins.MaxPerTenant"] = "admin",
        ["Identity.Roles.MaxPerTenant"] = "role",
        ["Tenancy.MaxDirectChildren"] = "subtenant",
        ["Identity.UserGroups.MaxPerTenant"] = "usergroup",
    };

    // Pool feature names → resource type (lowercase!)
    private static readonly Dictionary<string, string> PoolFeatureMap = new()
    {
        ["Identity.TotalAdminPool"] = "admin",
        ["Identity.TotalTenantPool"] = "subtenant",
    };

    public QuotaCounterProvisioner(
        IServiceProvider serviceProvider,
        ILogger<QuotaCounterProvisioner> logger
    )
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    /// <summary>
    /// Provisions or updates QuotaCounter rows for a tenant based on the edition's effective features.
    /// Called after a subscription is assigned/changed via SubscriptionChangedEvent.
    /// </summary>
    public async Task ProvisionAsync(
        Guid tenantId,
        Dictionary<string, string> effectiveFeatures,
        Guid? parentTenantId,
        CancellationToken ct = default
    )
    {
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IQuotaCounterRepository>();

            // Resolve AdminPoolMode
            var adminPoolMode = effectiveFeatures.GetValueOrDefault(
                "Identity.AdminPoolMode",
                "per_child"
            );

            // 1. Provision per-tenant quota counters
            foreach (var (featureName, resourceType) in QuotaFeatureMap)
            {
                if (!effectiveFeatures.TryGetValue(featureName, out var valueStr))
                    continue;

                if (!int.TryParse(valueStr, out var max))
                    continue;

                var counter = new QuotaCounter
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    ResourceType = resourceType,
                    Used = 0,
                    Reserved = 0,
                    Max = max,
                    PoolRootTenantId = null,
                    PoolMax = -1,
                };

                // Apply pool mode for Admin and SubTenant resource types
                ApplyPoolMode(counter, adminPoolMode, tenantId, parentTenantId, effectiveFeatures);

                await repo.UpsertAsync(counter, ct);

                _logger.LogDebug(
                    "Provisioned QuotaCounter for Tenant {TenantId}: {ResourceType} Max={Max}, PoolRoot={PoolRoot}, PoolMax={PoolMax}",
                    tenantId,
                    resourceType,
                    counter.Max,
                    counter.PoolRootTenantId,
                    counter.PoolMax
                );
            }

            _logger.LogInformation(
                "QuotaCounterProvisioner: Provisioned {Count} counters for Tenant {TenantId} with AdminPoolMode={Mode}",
                QuotaFeatureMap.Count,
                tenantId,
                adminPoolMode
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Error provisioning QuotaCounters for Tenant {TenantId}",
                tenantId
            );
        }
    }

    /// <summary>
    /// Applies AdminPoolMode logic to a QuotaCounter:
    /// - shared: parent+children share pool → PoolRootTenantId = root ancestor
    /// - separate: parent independent, children share pool → PoolRootTenantId set only for children
    /// - per_child: no pool, each gets own Max
    /// </summary>
    private void ApplyPoolMode(
        QuotaCounter counter,
        string adminPoolMode,
        Guid tenantId,
        Guid? parentTenantId,
        Dictionary<string, string> effectiveFeatures
    )
    {
        // Only apply pooling for admin and subtenant resource types
        var poolFeatureName = counter.ResourceType switch
        {
            "admin" => "Identity.TotalAdminPool",
            "subtenant" => "Identity.TotalTenantPool",
            _ => null,
        };

        if (poolFeatureName == null)
            return;

        if (
            !effectiveFeatures.TryGetValue(poolFeatureName, out var poolMaxStr)
            || !int.TryParse(poolMaxStr, out var poolMax)
            || poolMax == 0
        )
            return;

        switch (adminPoolMode)
        {
            case "shared":
                // Parent+children all share the same pool
                // Pool root = the tenant itself if no parent, or parent if this is a child
                counter.PoolRootTenantId = parentTenantId ?? tenantId;
                counter.PoolMax = poolMax;
                break;

            case "separate":
                if (parentTenantId.HasValue)
                {
                    // Child: participates in parent's pool
                    counter.PoolRootTenantId = parentTenantId.Value;
                    counter.PoolMax = poolMax;
                }
                // else: Parent gets its own Max only, no pool — PoolRootTenantId stays null
                break;

            case "per_child":
            default:
                // No pooling — each tenant gets its own Max
                // PoolRootTenantId stays null
                break;
        }
    }
}
