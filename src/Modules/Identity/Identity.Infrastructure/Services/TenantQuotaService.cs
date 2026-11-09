// FILE-EXCEPTION: file length
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Caching.Memory;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Enforces tenant quota limits with dual-source resolution:
///   1. IFeatureChecker (Edition-based limits from Entitlements module)
///   2. TenantSettings (legacy per-tenant configuration)
///
/// Resolution: FeatureChecker limit → TenantSettings limit → Unlimited (-1)
///
/// When the Entitlements module is not deployed, IFeatureChecker is NoOp
/// (returns -1 for all limits), so TenantSettings is the effective source.
///
/// Additionally integrates with IQuotaCounterService for:
///   - Counter maintenance (increment/decrement on create/delete)
///   - Pooled quota status (for dashboard display)
///   - Cached quota reads (30-second TTL)
/// </summary>
public class TenantQuotaService : ITenantQuotaService
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly IUserGroupRepository _userGroupRepository;
    private readonly IIdentityProviderRepository _identityProviderRepository;
    private readonly IOAuthApplicationRepository _oauthAppRepository;
    private readonly IUserRepository _userRepository;
    private readonly IFeatureChecker _featureChecker;
    private readonly IQuotaCounterService _quotaCounterService;
    private readonly IMemoryCache _cache;
    private readonly ILocalizer _l;

    private static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(30);

    public TenantQuotaService(
        ITenantRepository tenantRepository,
        IAdminRepository adminRepository,
        IRoleRepository roleRepository,
        IUserGroupRepository userGroupRepository,
        IIdentityProviderRepository identityProviderRepository,
        IOAuthApplicationRepository oauthAppRepository,
        IUserRepository userRepository,
        IFeatureChecker featureChecker,
        IQuotaCounterService quotaCounterService,
        IMemoryCache cache,
        ILocalizer localizer
    )
    {
        _tenantRepository = tenantRepository;
        _adminRepository = adminRepository;
        _roleRepository = roleRepository;
        _userGroupRepository = userGroupRepository;
        _identityProviderRepository = identityProviderRepository;
        _oauthAppRepository = oauthAppRepository;
        _userRepository = userRepository;
        _featureChecker = featureChecker;
        _quotaCounterService = quotaCounterService;
        _cache = cache;
        _l = localizer;
    }

    public async Task<Result> CanCreateAdminAsync(Guid tenantId, CancellationToken ct = default)
    {
        // Acquire row-level lock to serialize concurrent creates for the same tenant
        await _tenantRepository.LockTenantForQuotaAsync(tenantId, ct);

        var maxAdmins = await GetEffectiveLimitAsync(
            tenantId,
            "Identity.Admins.MaxPerTenant",
            s => s?.MaxAdmins ?? -1,
            ct
        );

        if (maxAdmins == -1)
            return Result.Success();

        var currentCount = await _adminRepository.CountByTenantIdAsync(tenantId, ct);
        if (currentCount >= maxAdmins)
        {
            return Error.Validation(
                ErrorCodes.QuotaExceeded,
                _l[
                    "quota.exceeded",
                    new
                    {
                        resource = _l.Entity("admin"),
                        current = currentCount,
                        max = maxAdmins,
                    }
                ]
            );
        }

        return Result.Success();
    }

    public async Task<Result> CanCreateUserAsync(Guid tenantId, CancellationToken ct = default)
    {
        // Acquire row-level lock to serialize concurrent creates for the same tenant
        await _tenantRepository.LockTenantForQuotaAsync(tenantId, ct);

        var maxUsers = await GetEffectiveLimitAsync(
            tenantId,
            "Identity.Users.MaxPerTenant",
            s => -1,
            ct
        );

        if (maxUsers == -1)
            return Result.Success();

        var currentCount = await _userRepository.CountAsync(
            u => u.TenantId == tenantId && !u.IsDeleted,
            ct
        );
        if (currentCount >= maxUsers)
        {
            return Error.Validation(
                ErrorCodes.QuotaExceeded,
                _l[
                    "quota.exceeded",
                    new
                    {
                        resource = _l.Entity("user"),
                        current = currentCount,
                        max = maxUsers,
                    }
                ]
            );
        }

        return Result.Success();
    }

    public async Task<Result> CanCreateRoleAsync(Guid tenantId, CancellationToken ct = default)
    {
        // Acquire row-level lock to serialize concurrent creates for the same tenant
        await _tenantRepository.LockTenantForQuotaAsync(tenantId, ct);

        var maxRoles = await GetEffectiveLimitAsync(
            tenantId,
            "Identity.Roles.MaxPerTenant",
            s => s?.MaxRoles ?? -1,
            ct
        );

        if (maxRoles == -1)
            return Result.Success();

        var currentCount = await _roleRepository.CountByTenantIdAsync(tenantId, ct);
        if (currentCount >= maxRoles)
        {
            return Error.Validation(
                ErrorCodes.QuotaExceeded,
                _l[
                    "quota.exceeded",
                    new
                    {
                        resource = _l.Entity("role"),
                        current = currentCount,
                        max = maxRoles,
                    }
                ]
            );
        }

        return Result.Success();
    }

    public async Task<Result> CanCreateSubTenantAsync(
        Guid parentTenantId,
        CancellationToken ct = default
    )
    {
        // Acquire row-level lock to serialize concurrent creates for the same parent
        await _tenantRepository.LockTenantForQuotaAsync(parentTenantId, ct);

        var maxSubTenants = await GetEffectiveLimitAsync(
            parentTenantId,
            "Tenancy.MaxDirectChildren",
            s => s?.MaxSubTenants ?? -1,
            ct
        );

        if (maxSubTenants == -1)
            return Result.Success();

        var currentCount = await _tenantRepository.CountChildrenAsync(parentTenantId, ct);
        if (currentCount >= maxSubTenants)
        {
            return Error.Validation(
                ErrorCodes.QuotaExceeded,
                _l[
                    "quota.exceeded",
                    new
                    {
                        resource = _l.Entity("subTenant"),
                        current = currentCount,
                        max = maxSubTenants,
                    }
                ]
            );
        }

        return Result.Success();
    }

    public async Task<Result> CanCreateUserGroupAsync(Guid tenantId, CancellationToken ct = default)
    {
        // Acquire row-level lock to serialize concurrent creates for the same tenant
        await _tenantRepository.LockTenantForQuotaAsync(tenantId, ct);

        var maxGroups = await GetEffectiveLimitAsync(
            tenantId,
            "Identity.UserGroups.MaxPerTenant",
            _ => -1, // No legacy TenantSettings field for user groups
            ct
        );

        if (maxGroups == -1)
            return Result.Success();

        var currentCount = await _userGroupRepository.CountByTenantIdAsync(tenantId, ct);
        if (currentCount >= maxGroups)
        {
            return Error.Validation(
                ErrorCodes.QuotaExceeded,
                _l[
                    "quota.exceeded",
                    new
                    {
                        resource = _l.Entity("userGroup"),
                        current = currentCount,
                        max = maxGroups,
                    }
                ]
            );
        }

        return Result.Success();
    }

    public async Task<Result> CanCreateIdentityProviderAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        await _tenantRepository.LockTenantForQuotaAsync(tenantId, ct);

        var maxProviders = await GetEffectiveLimitAsync(
            tenantId,
            "Identity.IdentityProviders.MaxPerTenant",
            _ => -1, // No legacy setting for this
            ct
        );

        if (maxProviders == -1)
            return Result.Success();

        var currentCount = await _identityProviderRepository.CountByTenantIdAsync(tenantId, ct);
        if (currentCount >= maxProviders)
        {
            return Error.Validation(
                ErrorCodes.QuotaExceeded,
                _l[
                    "quota.exceeded",
                    new
                    {
                        resource = "Identity Provider",
                        current = currentCount,
                        max = maxProviders,
                    }
                ]
            );
        }

        return Result.Success();
    }

    public async Task<Result> CanCreateOAuthApplicationAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        await _tenantRepository.LockTenantForQuotaAsync(tenantId, ct);

        var maxApps = await GetEffectiveLimitAsync(
            tenantId,
            "Identity.OAuthApps.MaxPerTenant",
            _ => -1, // No legacy setting for this
            ct
        );

        if (maxApps == -1)
            return Result.Success();

        var currentCount = await _oauthAppRepository.CountByTenantIdAsync(tenantId, ct);
        if (currentCount >= maxApps)
        {
            return Error.Validation(
                ErrorCodes.QuotaExceeded,
                _l[
                    "quota.exceeded",
                    new
                    {
                        resource = "OAuth App",
                        current = currentCount,
                        max = maxApps,
                    }
                ]
            );
        }

        return Result.Success();
    }

    public async Task<TenantQuotaStatus> GetQuotaStatusAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        var cacheKey = $"quota_status_{tenantId}";

        if (_cache.TryGetValue(cacheKey, out TenantQuotaStatus? cached) && cached != null)
            return cached;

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

        // Get pooled quota status (returns null if pooling not configured)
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

        _cache.Set(cacheKey, status, CacheDuration);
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

        // Invalidate cached quota status
        _cache.Remove($"quota_status_{tenantId}");
    }

    /// <inheritdoc />
    public async Task OnResourceDeletedAsync(
        Guid tenantId,
        string resourceType,
        CancellationToken ct = default
    )
    {
        await _quotaCounterService.DecrementUsedAsync(tenantId, resourceType, ct);

        // Invalidate cached quota status
        _cache.Remove($"quota_status_{tenantId}");
    }

    /// <summary>
    /// Resolve the effective quota limit using dual-source:
    ///   1. IFeatureChecker (Edition-based) — if not -1 (unlimited), this wins
    ///   2. TenantSettings (legacy) — fallback
    ///   3. -1 (unlimited) — if neither source has a limit
    /// </summary>
    private async Task<int> GetEffectiveLimitAsync(
        Guid tenantId,
        string featureName,
        Func<TenantSettings?, int> settingsSelector,
        CancellationToken ct
    )
    {
        // 1. Check FeatureChecker first (Edition-based)
        var featureLimit = await _featureChecker.GetLimitAsync(tenantId, featureName, ct);
        if (featureLimit != -1)
            return featureLimit;

        // 2. Fall back to TenantSettings
        var settings = await GetEffectiveSettingsAsync(tenantId, ct);
        var settingsLimit = settingsSelector(settings);
        return settingsLimit;
    }

    /// <summary>
    /// Gets effective settings for a tenant, with inheritance from parent if not set.
    /// </summary>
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
