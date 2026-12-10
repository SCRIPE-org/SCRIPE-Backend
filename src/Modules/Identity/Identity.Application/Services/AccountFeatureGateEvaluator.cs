using Core.Application.Abstractions;
using Identity.Application.DTOs.Account;

namespace Identity.Application.Services;

/// <summary>
/// Centralized tenant-edition feature evaluation helpers for Account Console queries and commands.
/// Eliminates duplicated entitlement lookups and keeps PAT scopes strictly aligned with active module features.
/// </summary>
internal static partial class AccountFeatureGateEvaluator
{
    internal enum ScopeGateKind
    {
        Unmapped = 0,
        IdentityCore = 1,
        FeatureFlags = 2,
    }

    internal readonly record struct ScopeGateResolution(
        ScopeGateKind Kind,
        IReadOnlyList<string> RequiredAnyFeatures
    )
    {
        public static ScopeGateResolution Unmapped => new(ScopeGateKind.Unmapped, []);
        public static ScopeGateResolution IdentityCore => new(ScopeGateKind.IdentityCore, []);

        public static ScopeGateResolution AnyFeature(params string[] flags) =>
            new(ScopeGateKind.FeatureFlags, flags);
    }

    internal static async Task<AccountFeatureFlagsDto> ResolveAccountFeatureFlagsAsync(
        bool isPlatformAdmin,
        Guid? tenantId,
        IFeatureChecker? featureChecker,
        CancellationToken ct
    )
    {
        if (isPlatformAdmin)
        {
            return new AccountFeatureFlagsDto(
                IntegrationsEnabled: true,
                TwoFactorEnabled: true,
                // Platform admins are not edition-gated and the SSO section must NEVER be hidden just
                // because nothing is linked yet (Catch-22): the real provider list / empty state is
                // delivered via AccountSecurityDto.AvailableSsoProviders.
                ExternalSsoEnabled: true,
                VacationDelegationEnabled: true,
                PlanAndQuotasEnabled: false
            );
        }

        if (featureChecker is null || tenantId is not Guid tid || tid == Guid.Empty)
        {
            return new AccountFeatureFlagsDto(
                IntegrationsEnabled: true,
                TwoFactorEnabled: true,
                ExternalSsoEnabled: true,
                VacationDelegationEnabled: true,
                PlanAndQuotasEnabled: true
            );
        }

        var integrationsEnabled = await IsIntegrationsApiKeysEnabledAsync(featureChecker, tid, ct);
        var twoFactorEnabled = await featureChecker.IsEnabledAsync(tid, "Identity.2FA.Enabled", ct);
        var externalSsoEnabled = await IsExternalSsoEnabledAsync(featureChecker, tid, ct);
        var vacationDelegationEnabled = await featureChecker.IsEnabledAsync(
            tid,
            "Identity.VacationDelegation",
            ct
        );

        return new AccountFeatureFlagsDto(
            IntegrationsEnabled: integrationsEnabled,
            TwoFactorEnabled: twoFactorEnabled,
            ExternalSsoEnabled: externalSsoEnabled,
            VacationDelegationEnabled: vacationDelegationEnabled,
            PlanAndQuotasEnabled: true
        );
    }

    internal static async Task<(
        bool IsTwoFactorFeatureEnabled,
        bool IsSsoFeatureEnabled,
        bool IsSecurityPageEnabled
    )> ResolveSecurityFeatureFlagsAsync(
        bool isPlatformAdmin,
        Guid? tenantId,
        IFeatureChecker? featureChecker,
        CancellationToken ct
    )
    {
        if (
            isPlatformAdmin
            || featureChecker is null
            || tenantId is not Guid tid
            || tid == Guid.Empty
        )
            return (true, true, true);

        var twoFactorEnabled = await featureChecker.IsEnabledAsync(tid, "Identity.2FA.Enabled", ct);
        var ssoEnabled = await IsExternalSsoEnabledAsync(featureChecker, tid, ct);
        var securityPageEnabled = await featureChecker.IsEnabledAsync(
            tid,
            "Identity.SecurityPage.Enabled",
            ct
        );

        return (twoFactorEnabled, ssoEnabled, securityPageEnabled);
    }

    internal static async Task<bool> IsIntegrationsApiKeysEnabledAsync(
        IFeatureChecker? featureChecker,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        if (featureChecker is null || tenantId is not Guid tid || tid == Guid.Empty)
            return true;

        var access = await featureChecker.IsEnabledAsync(tid, "Integrations.Access", ct);
        var enabled = await featureChecker.IsEnabledAsync(tid, "Integrations.Enabled", ct);
        var apiKeys = await featureChecker.IsEnabledAsync(tid, "Integrations.ApiKeys.Enabled", ct);
        return access && enabled && apiKeys;
    }

    internal static async Task<bool> IsExternalSsoEnabledAsync(
        IFeatureChecker? featureChecker,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        if (featureChecker is null || tenantId is not Guid tid || tid == Guid.Empty)
            return true;

        var extLogin = await featureChecker.IsEnabledAsync(
            tid,
            "Identity.ExternalLogin.Enabled",
            ct
        );
        var idpEnabled = await featureChecker.IsEnabledAsync(
            tid,
            "Identity.IdentityProviders.Enabled",
            ct
        );
        return extLogin || idpEnabled;
    }

    internal static async Task<AccountScopePolicyHelper.CallerCapabilityContext> FilterCapabilitiesByFeaturesAsync(
        AccountScopePolicyHelper.CallerCapabilityContext capability,
        Guid? tenantId,
        IFeatureChecker? featureChecker,
        CancellationToken ct
    )
    {
        if (
            capability.IsPlatformAdmin
            || featureChecker is null
            || tenantId is not Guid tid
            || tid == Guid.Empty
        )
            return capability;

        var cache = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        async Task<bool> CheckAsync(string featureName)
        {
            if (cache.TryGetValue(featureName, out var cached))
                return cached;

            var value = await featureChecker.IsEnabledAsync(tid, featureName, ct);
            cache[featureName] = value;
            return value;
        }

        async Task<bool> IsScopeAllowedAsync(string code, string? moduleKey)
        {
            var resolution = ResolveScopeGate(code, moduleKey);
            if (resolution.Kind == ScopeGateKind.IdentityCore)
                return true;

            if (resolution.Kind == ScopeGateKind.FeatureFlags)
            {
                foreach (var flag in resolution.RequiredAnyFeatures)
                {
                    if (await CheckAsync(flag))
                        return true;
                }
            }

            // Fail closed on unrecognized, unmapped, or disabled module scopes.
            return false;
        }

        var moduleLookup = capability.ScopeCatalog.ToDictionary(
            static s => s.Code,
            static s => s.ModuleKey,
            StringComparer.OrdinalIgnoreCase
        );

        var filteredCatalog = new List<AccountPatScopeOptionDto>(capability.ScopeCatalog.Count);
        foreach (var item in capability.ScopeCatalog)
        {
            if (await IsScopeAllowedAsync(item.Code, item.ModuleKey))
                filteredCatalog.Add(item);
        }

        var filteredPermissions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var code in capability.EffectivePermissions)
        {
            moduleLookup.TryGetValue(code, out var moduleKey);
            if (await IsScopeAllowedAsync(code, moduleKey))
                filteredPermissions.Add(code);
        }

        return capability with
        {
            EffectivePermissions = filteredPermissions,
            ScopeCatalog = filteredCatalog,
        };
    }

    internal static ScopeGateResolution ResolveScopeGate(string code, string? moduleKey)
    {
        foreach (var rule in ModuleFeatureRules)
        {
            if (MatchesModuleOrPrefix(code, moduleKey, rule.Modules, rule.CodePrefixes))
                return ScopeGateResolution.AnyFeature(rule.RequiredAnyFeatures);
        }

        if (MatchesModuleOrPrefix(code, moduleKey, EntitlementsModules, EntitlementsPrefixes))
            return ScopeGateResolution.AnyFeature(ResolveEntitlementsFeatureFlag(code));

        if (MatchesModuleOrPrefix(code, moduleKey, IdentityCoreModules, IdentityCorePrefixes))
            return ScopeGateResolution.IdentityCore;

        return ScopeGateResolution.Unmapped;
    }
}
