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

    /// <summary>
    /// Feature name → <c>QuotaCounter.ResourceType</c>. Feature names MUST match the seeders exactly.
    ///
    /// Resource types come from <see cref="QuotaResourceTypes"/> rather than string literals
    /// (VEN-01B): the consuming module reserves against the same constants, so a mismatch is a
    /// compile error instead of a silently unenforced quota. Public so the naming contract can be
    /// asserted by a test — this map and the reserving modules are the two halves of an agreement
    /// nothing else checks.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> QuotaFeatureMap = new Dictionary<
        string,
        string
    >
    {
        ["Identity.Admins.MaxPerTenant"] = QuotaResourceTypes.Admin,
        ["Identity.CustomerAccounts.MaxPerTenant"] = QuotaResourceTypes.CustomerAccount,
        ["Identity.Roles.MaxPerTenant"] = QuotaResourceTypes.Role,
        ["Tenancy.MaxDirectChildren"] = QuotaResourceTypes.SubTenant,
        ["Identity.UserGroups.MaxPerTenant"] = QuotaResourceTypes.UserGroup,
        ["CRM.MaxLeads"] = QuotaResourceTypes.CrmLead,
        ["CRM.MaxOpportunities"] = QuotaResourceTypes.CrmOpportunity,
        ["PartyKernel.Parties.MaxPerTenant"] = QuotaResourceTypes.Party,
        ["Integrations.ApiKeys.MaxPerTenant"] = QuotaResourceTypes.ApiKey,

        // VEN-01B. Absent until now, which is why booking quota was never enforced: no counter row
        // was ever created for this pair, and TryReserveSlotAsync grants when it finds none.
        ["Venue.MaxReservationsPerMonth"] = QuotaResourceTypes.Reservation,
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

                // A transient carrier for the pool-mode calculation only — never persisted, and
                // never a source of Used/Reserved. Provisioning writes limits and nothing else
                // (D-Q4); see UpsertLimitsAsync for why that is now structural.
                var limits = new QuotaCounter
                {
                    TenantId = tenantId,
                    ResourceType = resourceType,
                    Max = max,
                    PoolRootTenantId = null,
                    PoolMax = -1,
                };

                // Apply pool mode for Admin and SubTenant resource types
                ApplyPoolMode(limits, adminPoolMode, tenantId, parentTenantId, effectiveFeatures);

                await repo.UpsertLimitsAsync(
                    tenantId,
                    resourceType,
                    limits.Max,
                    limits.PoolRootTenantId,
                    limits.PoolMax,
                    ct
                );

                _logger.LogDebug(
                    "Provisioned QuotaCounter for Tenant {TenantId}: {ResourceType} Max={Max}, PoolRoot={PoolRoot}, PoolMax={PoolMax}",
                    tenantId,
                    resourceType,
                    limits.Max,
                    limits.PoolRootTenantId,
                    limits.PoolMax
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
    /// VEN-01B revocation policy: zero every limit for the tenant, keeping the counter rows.
    ///
    /// Max = 0 rather than deleting: a deleted row would read as "no quota regime provisioned" and
    /// silently RE-ENABLE unlimited booking, the exact inversion of the intent. Retaining the row
    /// also preserves Used, which VEN-11's monthly reset and reconciliation both need, and leaves
    /// already-confirmed bookings untouched — this changes what may be created next, not what
    /// already exists.
    /// </summary>
    public async Task RevokeAsync(Guid tenantId, CancellationToken ct = default)
    {
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IQuotaCounterRepository>();

            var zeroed = await repo.SetMaxForTenantAsync(tenantId, 0, ct);

            _logger.LogInformation(
                "QuotaCounterProvisioner: revoked {Count} quota counters for Tenant {TenantId} (Max=0, usage retained)",
                zeroed,
                tenantId
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error revoking QuotaCounters for Tenant {TenantId}", tenantId);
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
