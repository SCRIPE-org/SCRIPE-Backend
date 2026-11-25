using System.Collections.Frozen;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;

namespace Core.Application.Services;

/// <summary>
/// Singleton in-memory catalog backed by registered <see cref="IModulePermissionProvider"/> instances.
/// </summary>
public sealed class PermissionCatalogCache : IPermissionCatalogCache
{
    private readonly FrozenDictionary<string, PermissionDefinition> _byCode;
    private readonly IReadOnlyCollection<PermissionDefinition> _all;

    /// <summary>
    /// Initializes the permission catalog from all registered module permission providers.
    /// </summary>
    public PermissionCatalogCache(IEnumerable<IModulePermissionProvider> providers)
    {
        ArgumentNullException.ThrowIfNull(providers);

        var normalized = new Dictionary<string, PermissionDefinition>(
            StringComparer.OrdinalIgnoreCase
        );

        foreach (var provider in providers)
        {
            foreach (var definition in provider.GetPermissions())
            {
                var item = definition with
                {
                    Category = definition.Category ?? string.Empty,
                    RequiredModule = definition.RequiredModule ?? provider.ModuleName,
                };

                if (!normalized.TryAdd(item.Code, item))
                {
                    throw new InvalidOperationException(
                        $"Duplicate permission definition '{item.Code}' declared by module '{item.RequiredModule}'."
                    );
                }
            }
        }

        _all = normalized.Values.ToArray();
        _byCode = normalized.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
    }

    /// <inheritdoc />
    public IReadOnlyCollection<PermissionDefinition> GetAll() => _all;

    /// <inheritdoc />
    public PermissionDefinition? GetByCode(string permissionCode)
    {
        if (string.IsNullOrWhiteSpace(permissionCode))
            return null;

        return _byCode.TryGetValue(permissionCode.Trim(), out var def) ? def : null;
    }

    /// <inheritdoc />
    public IReadOnlyList<string> GetRequiredFeatures(string permissionCode) =>
        GetByCode(permissionCode)?.GetEffectiveRequiredFeatures() ?? [];

    /// <inheritdoc />
    public bool IsGloballyAvailable(string permissionCode) =>
        GetByCode(permissionCode)?.IsGloballyAvailable == true;

    /// <inheritdoc />
    public bool IsPlatformOnly(string permissionCode) =>
        GetByCode(permissionCode)?.PlatformOnly == true;

    /// <inheritdoc />
    public bool IsFeatureSatisfied(
        string permissionCode,
        IReadOnlyDictionary<string, string>? effectiveFeatures
    )
    {
        var def = GetByCode(permissionCode);
        if (def is null)
            return false;

        var requiredFeatures = def.GetEffectiveRequiredFeatures();
        if (requiredFeatures.Count == 0)
            return def.IsGloballyAvailable;

        if (effectiveFeatures is null || effectiveFeatures.Count == 0)
            return false;

        foreach (var featureKey in requiredFeatures)
        {
            if (TryIsFeatureTrue(effectiveFeatures, featureKey))
                return true;
        }

        return false;
    }

    private static bool TryIsFeatureTrue(
        IReadOnlyDictionary<string, string> effectiveFeatures,
        string featureKey
    )
    {
        if (effectiveFeatures.TryGetValue(featureKey, out var value))
            return value.Equals("true", StringComparison.OrdinalIgnoreCase);

        foreach (var entry in effectiveFeatures)
        {
            if (entry.Key.Equals(featureKey, StringComparison.OrdinalIgnoreCase))
                return entry.Value.Equals("true", StringComparison.OrdinalIgnoreCase);
        }

        return false;
    }
}
