using Core.Application.Abstractions;
using Identity.Application.DTOs.Account;

namespace Identity.Application.Services;

/// <summary>
/// Centralized tenant-edition feature evaluation helpers for Account Console queries and commands.
/// Eliminates duplicated entitlement lookups and keeps PAT scopes strictly aligned with active module features.
/// </summary>
internal static class AccountFeatureGateEvaluator
{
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
        if (isPlatformAdmin)
        {
            return (true, true, true);
        }

        if (featureChecker is null || tenantId is not Guid tid || tid == Guid.Empty)
        {
            return (true, true, true);
        }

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
            if (IsModuleMatch(code, moduleKey, "CRM", "crm."))
                return await CheckAsync("CRM.Enabled");

            if (IsVenueScope(code, moduleKey))
                return await CheckAsync("Venue.Enabled");

            if (IsModuleMatch(code, moduleKey, "Analytics", "analytics."))
                return await CheckAsync("Analytics.Enabled");

            if (IsModuleMatch(code, moduleKey, "Compliance", "compliance."))
                return await CheckAsync("Compliance.Enabled");

            if (IsModuleMatch(code, moduleKey, "DataTransfer", "datatransfer."))
                return await CheckAsync("DataTransfer.Access")
                    || await CheckAsync("DataTransfer.Enabled");

            if (IsModuleMatch(code, moduleKey, "CustomFields", "customfields."))
                return await CheckAsync("CustomFields.Enabled");

            if (IsModuleMatch(code, moduleKey, "Integrations", "integrations."))
                return await CheckAsync("Integrations.Enabled");

            if (IsModuleMatch(code, moduleKey, "Academy", "academy."))
                return await CheckAsync("Academy.Enabled");

            if (IsModuleMatch(code, moduleKey, "FootballIntelligence", "football"))
                return await CheckAsync("FootballIntelligence.Enabled");

            return true;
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

    private static bool IsModuleMatch(
        string code,
        string? moduleKey,
        string targetModule,
        string codePrefix
    ) =>
        string.Equals(moduleKey, targetModule, StringComparison.OrdinalIgnoreCase)
        || code.StartsWith(codePrefix, StringComparison.OrdinalIgnoreCase);

    private static bool IsVenueScope(string code, string? moduleKey) =>
        string.Equals(moduleKey, "Venue", StringComparison.OrdinalIgnoreCase)
        || string.Equals(moduleKey, "FacilityOperations", StringComparison.OrdinalIgnoreCase)
        || string.Equals(moduleKey, "ResourceSchedulingBooking", StringComparison.OrdinalIgnoreCase)
        || code.StartsWith("venue.", StringComparison.OrdinalIgnoreCase)
        || code.StartsWith("booking", StringComparison.OrdinalIgnoreCase)
        || code.StartsWith("facilities.", StringComparison.OrdinalIgnoreCase)
        || code.StartsWith("reservations.", StringComparison.OrdinalIgnoreCase);
}
