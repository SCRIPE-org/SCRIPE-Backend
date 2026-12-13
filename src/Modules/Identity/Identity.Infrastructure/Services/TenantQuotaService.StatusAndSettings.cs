using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Cached quota status queries, usage reconciliation, and effective-limit lookup for <see cref="TenantQuotaService"/>.
/// </summary>
public partial class TenantQuotaService
{
    /// <inheritdoc />
    public async Task<TenantQuotaStatus> GetQuotaStatusAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        var distCacheKey = $"Tenant:quota_status:{tenantId:N}";
        if (_distributedCache is not null)
        {
            var distCached = await _distributedCache.GetAsync<TenantQuotaStatus>(distCacheKey, ct);
            if (distCached is not null)
                return distCached;
        }
        else
        {
            var cacheKey = $"quota_status_{tenantId}";
            if (_cache.TryGetValue(cacheKey, out TenantQuotaStatus? cached) && cached != null)
                return cached;
        }

        var maxAdmins = await GetEffectiveLimitAsync(
            tenantId,
            "Identity.Admins.MaxPerTenant",
            s => s?.MaxAdmins ?? -1,
            ct
        );
        var maxRoles = await GetEffectiveLimitAsync(
            tenantId,
            "Identity.Roles.MaxPerTenant",
            s => s?.MaxRoles ?? -1,
            ct
        );
        var maxSubTenants = await GetEffectiveLimitAsync(
            tenantId,
            "Tenancy.MaxDirectChildren",
            s => s?.MaxSubTenants ?? -1,
            ct
        );
        var maxUserGroups = await GetEffectiveLimitAsync(
            tenantId,
            "Identity.UserGroups.MaxPerTenant",
            _ => -1,
            ct
        );

        var currentAdmins = await _adminRepository.CountByTenantIdAsync(tenantId, ct);
        var currentRoles = await _roleRepository.CountByTenantIdAsync(tenantId, ct);
        var currentSubTenants = await _tenantRepository.CountChildrenAsync(tenantId, ct);
        var currentUserGroups = await _userGroupRepository.CountByTenantIdAsync(tenantId, ct);

        var adminPool = await _quotaCounterService.GetPoolStatusAsync(tenantId, "admin", ct);
        var tenantPool = await _quotaCounterService.GetPoolStatusAsync(tenantId, "subtenant", ct);

        var status = new TenantQuotaStatus(
            CurrentAdmins: currentAdmins,
            MaxAdmins: maxAdmins,
            CurrentRoles: currentRoles,
            MaxRoles: maxRoles,
            CurrentSubTenants: currentSubTenants,
            MaxSubTenants: maxSubTenants,
            CurrentUserGroups: currentUserGroups,
            MaxUserGroups: maxUserGroups,
            PooledAdminsUsed: adminPool?.PoolUsed,
            PooledAdminsMax: adminPool?.PoolMax,
            PooledTenantsUsed: tenantPool?.PoolUsed,
            PooledTenantsMax: tenantPool?.PoolMax
        );

        if (_distributedCache is not null)
        {
            await _distributedCache.SetAsync(distCacheKey, status, CacheDuration, ct);
        }
        else
        {
            _cache.Set($"quota_status_{tenantId}", status, CacheDuration);
        }
        return status;
    }

    /// <inheritdoc />
    public async Task OnResourceCreatedAsync(
        Guid tenantId,
        string resourceType,
        CancellationToken ct = default
    )
    {
        await _quotaCounterService.IncrementUsedAsync(tenantId, resourceType, ct);
        await EvictQuotaStatusCacheBestEffortAsync(tenantId, ct);
    }

    /// <inheritdoc />
    public async Task OnResourceDeletedAsync(
        Guid tenantId,
        string resourceType,
        CancellationToken ct = default
    )
    {
        await _quotaCounterService.DecrementUsedAsync(tenantId, resourceType, ct);
        await EvictQuotaStatusCacheBestEffortAsync(tenantId, ct);
    }

    private async Task EvictQuotaStatusCacheBestEffortAsync(Guid tenantId, CancellationToken ct)
    {
        if (_distributedCache is null)
        {
            _cache.Remove($"quota_status_{tenantId}");
            return;
        }

        try
        {
            await _distributedCache.RemoveAsync($"Tenant:quota_status:{tenantId:N}", ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger?.LogWarning(
                ex,
                "Best-effort quota status cache eviction failed for tenant {TenantId}; continuing without interrupting caller.",
                tenantId
            );
        }
    }

    private async Task<Result> CheckQuotaAsync(
        Guid tenantId,
        string featureName,
        Func<TenantSettings?, int> settingsSelector,
        Func<CancellationToken, Task<int>> countAsync,
        string resourceLabel,
        CancellationToken ct
    )
    {
        var maxLimit = await GetEffectiveLimitAsync(tenantId, featureName, settingsSelector, ct);
        if (maxLimit == -1)
            return Result.Success();

        // Acquire row-level lock to serialize concurrent creates for the same tenant when a finite limit applies.
        await _tenantRepository.LockTenantForQuotaAsync(tenantId, ct);

        var currentCount = await countAsync(ct);
        if (currentCount >= maxLimit)
        {
            return Error.Validation(
                ErrorCodes.QuotaExceeded,
                _l[
                    "quota.exceeded",
                    new
                    {
                        resource = resourceLabel,
                        current = currentCount,
                        max = maxLimit,
                    }
                ]
            );
        }

        return Result.Success();
    }

    private async Task<int> GetEffectiveLimitAsync(
        Guid tenantId,
        string featureName,
        Func<TenantSettings?, int> settingsSelector,
        CancellationToken ct
    )
    {
        var featureLimit = await _featureChecker.GetLimitAsync(tenantId, featureName, ct);
        if (featureLimit != -1)
            return featureLimit;

        var settings = await GetEffectiveSettingsAsync(tenantId, ct);
        return settingsSelector(settings);
    }

    private async Task<TenantSettings?> GetEffectiveSettingsAsync(
        Guid tenantId,
        CancellationToken ct
    )
    {
        var tenant = await _tenantRepository.GetByIdAsync(
            tenantId,
            ["Settings", "ParentTenant.Settings"],
            ct
        );
        if (tenant == null)
            return null;

        if (tenant.Settings != null)
            return tenant.Settings;

        if (tenant.ParentTenantId.HasValue)
            return await GetEffectiveSettingsAsync(tenant.ParentTenantId.Value, ct);

        return null;
    }
}
