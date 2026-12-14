using Core.Application.Caching;
using Identity.Domain.Entities;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Tenant-scoped caching helpers for inherited security policy settings evaluated by
/// <see cref="SecurityPolicyService"/>.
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

    /// <summary>
    /// Builds the tenant-scoped cache key for inherited <see cref="TenantSettings"/> security fields
    /// under the <c>TenantSettings:</c> invalidation prefix.
    /// </summary>
    public static string BuildEffectiveSecurityPolicyCacheKey(Guid tenantId) =>
        TenantCacheScope.BuildScopedPrefix(
            tenantId,
            $"TenantSettings:EffectiveSecurityPolicy:{tenantId:N}"
        );

    private async Task<CachedEffectiveSecuritySettings> LoadEffectiveSecuritySettingsSnapshotAsync(
        Guid? tenantId,
        CancellationToken ct
    )
    {
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return CachedEffectiveSecuritySettings.Empty;
        }

        if (_cacheService is not null)
        {
            var cacheKey = BuildEffectiveSecurityPolicyCacheKey(tenantId.Value);
            var cached = await _cacheService.GetAsync<CachedEffectiveSecuritySettings>(
                cacheKey,
                ct
            );
            if (cached is not null)
            {
                return cached;
            }

            var resolved = await GetEffectiveTenantSettingsAsync(tenantId, ct);
            var snapshot = CachedEffectiveSecuritySettings.FromEntity(resolved);
            await _cacheService.SetAsync(cacheKey, snapshot, PolicySettingsCacheTtl, ct);
            return snapshot;
        }

        var direct = await GetEffectiveTenantSettingsAsync(tenantId, ct);
        return CachedEffectiveSecuritySettings.FromEntity(direct);
    }
}
