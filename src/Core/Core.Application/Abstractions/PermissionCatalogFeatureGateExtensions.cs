namespace Core.Application.Abstractions;

/// <summary>
/// Runtime feature-satisfaction helpers combining <see cref="IPermissionCatalogCache"/> metadata
/// with live tenant <see cref="IFeatureChecker"/> evaluation.
/// </summary>
public static class PermissionCatalogFeatureGateExtensions
{
    /// <summary>
    /// Evaluates whether <paramref name="permissionCode"/> is enabled for <paramref name="tenantId"/>
    /// against live <paramref name="featureChecker"/> state.
    /// Fails closed when the permission is unknown or all effective required features are disabled.
    /// </summary>
    public static async Task<bool> IsPermissionFeatureEnabledAsync(
        this IPermissionCatalogCache catalog,
        string permissionCode,
        IFeatureChecker featureChecker,
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(featureChecker);

        var def = catalog.GetByCode(permissionCode);
        if (def is null)
            return false;

        if (def.PlatformOnly || def.IsGloballyAvailable)
            return true;

        var requiredFeatures = def.GetEffectiveRequiredFeatures();
        if (requiredFeatures.Count == 0)
            return false;

        foreach (var featureKey in requiredFeatures)
        {
            if (await featureChecker.IsEnabledAsync(tenantId, featureKey, ct))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Evaluates distinct feature requirements once for <paramref name="permissionCodes"/> on
    /// <paramref name="tenantId"/> and returns the subset of codes whose live feature requirements
    /// are satisfied (preserving <c>PlatformOnly</c> codes unchecked for caller-side platform enforcement).
    /// </summary>
    public static async Task<HashSet<string>> FilterFeatureEnabledPermissionsAsync(
        this IPermissionCatalogCache catalog,
        IEnumerable<string> permissionCodes,
        IFeatureChecker featureChecker,
        Guid tenantId,
        bool allowPlatformOnly = true,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(featureChecker);

        var distinctFeatureKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var candidateCodes = new List<string>();

        foreach (var rawCode in permissionCodes)
        {
            if (string.IsNullOrWhiteSpace(rawCode))
                continue;

            var code = rawCode.Trim();
            candidateCodes.Add(code);

            var def = catalog.GetByCode(code);
            if (def is null || def.PlatformOnly || def.IsGloballyAvailable)
                continue;

            foreach (var featureKey in def.GetEffectiveRequiredFeatures())
            {
                distinctFeatureKeys.Add(featureKey);
            }
        }

        var evaluatedFeatures = new Dictionary<string, string>(
            distinctFeatureKeys.Count,
            StringComparer.OrdinalIgnoreCase
        );
        foreach (var featureKey in distinctFeatureKeys)
        {
            var isEnabled = await featureChecker.IsEnabledAsync(tenantId, featureKey, ct);
            evaluatedFeatures[featureKey] = isEnabled ? "true" : "false";
        }

        var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var code in candidateCodes)
        {
            var def = catalog.GetByCode(code);
            if (def is null)
                continue;

            if (def.PlatformOnly)
            {
                if (allowPlatformOnly)
                    allowed.Add(code);
                continue;
            }

            if (catalog.IsFeatureSatisfied(code, evaluatedFeatures))
                allowed.Add(code);
        }

        return allowed;
    }

    /// <summary>
    /// Resolves the distinct module names owning non-platform-only permissions marked
    /// <c>IsGloballyAvailable</c> so non-revocation module syncs never accidentally revoke global permissions.
    /// </summary>
    public static IReadOnlyList<string> GetGloballyAvailableTenantModules(
        this IPermissionCatalogCache catalog
    )
    {
        ArgumentNullException.ThrowIfNull(catalog);

        return catalog
            .GetAll()
            .Where(p =>
                !p.PlatformOnly
                && p.IsGloballyAvailable
                && !string.IsNullOrWhiteSpace(p.RequiredModule)
            )
            .Select(p => p.RequiredModule!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
