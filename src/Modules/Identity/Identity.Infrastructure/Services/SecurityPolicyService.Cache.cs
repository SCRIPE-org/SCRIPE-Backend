using Core.Application.Caching;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity;
using Identity.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Node-level tenant-scoped caching helpers for inherited security policy settings evaluated by
/// <see cref="SecurityPolicyService"/>. Caching each node independently under its own
/// <c>t={nodeId:N}:TenantSettings:</c> prefix ensures that self-service or rollback invalidations on
/// an ancestor node immediately propagate to all inheriting child tenants without waiting for child
/// TTL expiry.
/// </summary>
public sealed partial class SecurityPolicyService
{
    private static readonly TimeSpan PolicySettingsCacheTtl = TimeSpan.FromMinutes(2);

    internal sealed record CachedEffectiveSecuritySettings(
        bool HasSettings,
        int PasswordMinLength,
        int PasswordHistoryCount,
        int? PasswordExpiryDays,
        bool PasswordRequireUppercase,
        bool PasswordRequireLowercase,
        bool PasswordRequireNumber,
        bool PasswordRequireSpecial,
        bool CheckBreachedPasswords,
        int LoginLockoutThreshold,
        int LoginLockoutMinutes,
        bool Require2FA
    )
    {
        public static readonly CachedEffectiveSecuritySettings Empty = new(
            HasSettings: false,
            PasswordMinLength: 0,
            PasswordHistoryCount: 0,
            PasswordExpiryDays: null,
            PasswordRequireUppercase: true,
            PasswordRequireLowercase: false,
            PasswordRequireNumber: true,
            PasswordRequireSpecial: false,
            CheckBreachedPasswords: true,
            LoginLockoutThreshold: 0,
            LoginLockoutMinutes: 0,
            Require2FA: false
        );

        public static CachedEffectiveSecuritySettings FromEntity(TenantSettings? settings) =>
            settings is null
                ? Empty
                : new(
                    HasSettings: true,
                    PasswordMinLength: settings.PasswordMinLength,
                    PasswordHistoryCount: settings.PasswordHistoryCount,
                    PasswordExpiryDays: settings.PasswordExpiryDays,
                    PasswordRequireUppercase: settings.PasswordRequireUppercase,
                    PasswordRequireLowercase: settings.PasswordRequireLowercase,
                    PasswordRequireNumber: settings.PasswordRequireNumber,
                    PasswordRequireSpecial: settings.PasswordRequireSpecial,
                    CheckBreachedPasswords: settings.CheckBreachedPasswords,
                    LoginLockoutThreshold: settings.LoginLockoutThreshold,
                    LoginLockoutMinutes: settings.LoginLockoutMinutes,
                    Require2FA: settings.Require2FA
                );
    }

    internal sealed record CachedTenantSettingsNode(
        Guid? ParentTenantId,
        CachedEffectiveSecuritySettings Settings
    );

    /// <summary>
    /// Builds the tenant-scoped cache key for an individual tenant node's own
    /// <see cref="TenantSettings"/> snapshot and parent link under the <c>TenantSettings:</c>
    /// invalidation prefix.
    /// </summary>
    public static string BuildTenantSettingsNodeCacheKey(Guid tenantId) =>
        TenantCacheScope.BuildScopedPrefix(tenantId, $"TenantSettings:Node:{tenantId:N}");

    private async Task<CachedEffectiveSecuritySettings> LoadEffectiveSecuritySettingsSnapshotAsync(
        Guid? tenantId,
        CancellationToken ct
    )
    {
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return CachedEffectiveSecuritySettings.Empty;
        }

        var visited = new HashSet<Guid>();
        var currentId = tenantId;

        for (var depth = 0; depth < MaxInheritanceDepth && currentId.HasValue; depth++)
        {
            if (!visited.Add(currentId.Value))
            {
                _logger.LogWarning(
                    "Detected cycle in TenantSettings parent hierarchy at tenant {TenantId} (depth {Depth})",
                    currentId.Value,
                    depth
                );
                return CachedEffectiveSecuritySettings.Empty;
            }

            var node = await LoadTenantSettingsNodeAsync(currentId.Value, ct);
            if (node is null)
            {
                return CachedEffectiveSecuritySettings.Empty;
            }

            if (node.Settings.HasSettings)
            {
                return node.Settings;
            }

            currentId = node.ParentTenantId;
        }

        if (currentId.HasValue)
        {
            _logger.LogWarning(
                "TenantSettings hierarchy exceeded max inheritance depth {MaxDepth} starting at tenant {TenantId}",
                MaxInheritanceDepth,
                tenantId.Value
            );
        }

        return CachedEffectiveSecuritySettings.Empty;
    }

    private async Task<CachedTenantSettingsNode?> LoadTenantSettingsNodeAsync(
        Guid nodeId,
        CancellationToken ct
    )
    {
        var cacheKey = BuildTenantSettingsNodeCacheKey(nodeId);
        if (_cacheService is not null)
        {
            var cached = await _cacheService.GetAsync<CachedTenantSettingsNode>(cacheKey, ct);
            if (cached is not null)
            {
                return cached;
            }
        }

        using var rlsScope = _rlsElevation?.Begin(
            RlsElevationReason.IdentityResolution,
            "SecurityPolicyService.LoadTenantSettingsNodeAsync"
        )
            ?? RlsElevationScope.BeginAmbient(
                RlsElevationReason.IdentityResolution,
                "SecurityPolicyService.LoadTenantSettingsNodeAsync"
            );

        var tenant = await _tenantRepository.GetByIdWithSettingsReadOnlyAsync(nodeId, ct);
        if (tenant is null)
        {
            return null;
        }

        var node = new CachedTenantSettingsNode(
            tenant.ParentTenantId,
            CachedEffectiveSecuritySettings.FromEntity(tenant.Settings)
        );

        if (_cacheService is not null)
        {
            await _cacheService.SetAsync(cacheKey, node, PolicySettingsCacheTtl, ct);
        }

        return node;
    }
}
