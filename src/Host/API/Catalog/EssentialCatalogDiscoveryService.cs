using Core.Application.Abstractions.Seeding;
using Core.Domain.ReferenceData;
using Core.Infrastructure.Architecture;
using Entitlements.Domain.Entities;
using Entitlements.Infrastructure.Persistence.Seeding;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence.Seeding;

namespace API.Catalog;

/// <summary>
/// Discovers the authoritative code-defined platform baseline catalog across all
/// registered <see cref="IModulePermissionProvider"/>, <see cref="IModuleFeatureProvider"/>,
/// <see cref="IModuleMenuProvider"/>, <see cref="EditionSeeder"/>, and <see cref="IModuleSeeder"/> registrations.
/// </summary>
public sealed class EssentialCatalogDiscoveryService
{
    private readonly IEnumerable<IModulePermissionProvider> _permissionProviders;
    private readonly IEnumerable<IModuleFeatureProvider> _featureProviders;
    private readonly IEnumerable<IModuleMenuProvider> _menuProviders;
    private readonly IEnumerable<IModuleSeeder> _moduleSeeders;

    public EssentialCatalogDiscoveryService(
        IEnumerable<IModulePermissionProvider> permissionProviders,
        IEnumerable<IModuleFeatureProvider> featureProviders,
        IEnumerable<IModuleMenuProvider> menuProviders,
        IEnumerable<IModuleSeeder> moduleSeeders
    )
    {
        _permissionProviders = permissionProviders;
        _featureProviders = featureProviders;
        _menuProviders = menuProviders;
        _moduleSeeders = moduleSeeders;
    }

    /// <summary>Builds the complete in-memory catalog snapshot without querying the database.</summary>
    public CatalogSnapshot Discover()
    {
        var permissionProviders = _permissionProviders.ToList();
        var featureProviders = _featureProviders.ToList();
        var menuProviders = _menuProviders.ToList();
        var moduleSeeders = _moduleSeeders
            .OrderBy(s => s.Order)
            .ThenBy(s => s.ModuleName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var permissions = DiscoverPermissions(permissionProviders);
        var features = DiscoverFeatures(featureProviders);
        var editions = DiscoverEditions(features);
        var workspaces = WorkspaceSeeder
            .ResolveCanonicalDefinitions(menuProviders)
            .Select(w => new CatalogWorkspaceItem(
                w.Key,
                w.NameEn,
                w.NameAr,
                w.Icon,
                w.SortOrder,
                w.Type.ToString(),
                w.ContextScope.ToString(),
                w.FeatureFlag,
                w.HomeRoute,
                w.PlatformHomeRoute,
                w.RequiredPermission,
                w.RenamedFrom?.ToList() ?? []
            ))
            .ToList();

        var menus = DiscoverMenus(menuProviders);
        var seederItems = moduleSeeders
            .Select(s => new CatalogModuleSeederItem(s.ModuleName, s.Order, s.GetType().Name))
            .ToList();

        var scripeEligibleCount = permissions.Count(p => p.ScripeInternalEligible);
        var spec = new CatalogScripeInternalSpec(
            InternalTenantConstants.ScripeTenantCode,
            InternalTenantConstants.ScripeTenantName,
            InternalTenantConstants.ScripeInternalEditionName,
            InternalTenantConstants.ScripeTenantSuperAdminRoleCode,
            InternalTenantConstants.ScripeTenantAdminUsername,
            scripeEligibleCount
        );

        var summary = new CatalogSummary(
            permissionProviders.Count,
            permissions.Count,
            permissions.Count(p => p.PlatformOnly),
            permissions.Count(p => !p.PlatformOnly),
            scripeEligibleCount,
            featureProviders.Count,
            features.Count,
            editions.Count,
            menuProviders.Count,
            workspaces.Count,
            menus.Count,
            seederItems.Count
        );

        return new CatalogSnapshot(
            DateTime.UtcNow,
            summary,
            permissions,
            features,
            editions,
            workspaces,
            menus,
            seederItems,
            spec
        );
    }

    internal static bool IsScripeInternalEligible(CatalogPermissionItem p) =>
        !p.PlatformOnly
        && !p.Resource.StartsWith("System.", StringComparison.OrdinalIgnoreCase)
        && !string.Equals(p.RequiredModule, "Plugins", StringComparison.OrdinalIgnoreCase)
        && !string.Equals(p.RequiredModule, "Marketplace", StringComparison.OrdinalIgnoreCase);

    private static List<CatalogPermissionItem> DiscoverPermissions(
        List<IModulePermissionProvider> providers
    )
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var list = new List<CatalogPermissionItem>();
        var order = 0;

        foreach (var provider in providers)
        {
            foreach (var raw in provider.GetPermissions())
            {
                var def = raw with
                {
                    Category = raw.Category ?? string.Empty,
                    RequiredModule = raw.RequiredModule ?? provider.ModuleName,
                    RequiredFeature = raw.RequiredFeature
                        ?? raw.GetEffectiveRequiredFeatures().FirstOrDefault(),
                };
                var code = $"{def.Resource}.{def.Action}";
                var currentOrder = order++;
                if (!seen.Add(code))
                {
                    continue;
                }

                var eligible =
                    !def.PlatformOnly
                    && !def.Resource.StartsWith("System.", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(
                        def.RequiredModule,
                        "Plugins",
                        StringComparison.OrdinalIgnoreCase
                    )
                    && !string.Equals(
                        def.RequiredModule,
                        "Marketplace",
                        StringComparison.OrdinalIgnoreCase
                    );

                list.Add(
                    new CatalogPermissionItem(
                        code,
                        def.Resource,
                        def.Action,
                        def.NameEn,
                        def.NameAr,
                        def.DescriptionEn,
                        def.DescriptionAr,
                        def.Category ?? string.Empty,
                        def.RequiredModule ?? provider.ModuleName,
                        def.RequiredFeature,
                        def.PlatformOnly,
                        def.IsGloballyAvailable,
                        eligible,
                        currentOrder,
                        def.DefaultRoles?.ToList() ?? [],
                        def.RenamedFrom?.ToList() ?? []
                    )
                );
            }
        }

        return list;
    }

    private static List<CatalogFeatureItem> DiscoverFeatures(List<IModuleFeatureProvider> providers)
    {
        return providers
            .SelectMany(p => p.GetFeatures())
            .GroupBy(f => f.Key, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.Last())
            .OrderBy(f => f.SortOrder)
            .Select(f =>
            {
                var dot = f.Key.IndexOf('.');
                var mod = dot > 0 ? f.Key[..dot] : f.Key;
                var hidden =
                    f.Key == "Identity.AdminPoolMode"
                    || f.Key == "Identity.TotalAdminPool"
                    || f.Key == "Identity.TotalTenantPool"
                    || f.Key.StartsWith("Entitlements.", StringComparison.OrdinalIgnoreCase);

                return new CatalogFeatureItem(
                    f.Key,
                    mod,
                    f.NameEn,
                    f.NameAr,
                    f.DescriptionEn,
                    f.ValueType,
                    f.DefaultValue,
                    f.Category,
                    f.SortOrder,
                    !hidden,
                    f.IsMarketingOnly,
                    f.RenamedFrom?.ToList() ?? []
                );
            })
            .ToList();
    }

    private static List<CatalogEditionItem> DiscoverEditions(List<CatalogFeatureItem> features)
    {
        var stubMap = new Dictionary<string, Feature>(StringComparer.OrdinalIgnoreCase);
        var idToKey = new Dictionary<Guid, string>();

        foreach (var f in features)
        {
            var id = Guid.NewGuid();
            var valueType = f.ValueType.Trim().ToLowerInvariant() switch
            {
                "numeric" => FeatureValueType.Numeric,
                "string" => FeatureValueType.Text,
                _ => FeatureValueType.Boolean,
            };

            stubMap[f.Key] = new Feature
            {
                Id = id,
                Name = f.Key,
                ValueType = valueType,
            };
            idToKey[id] = f.Key;
        }

        var result = new List<CatalogEditionItem>();
        foreach (var spec in EditionSeeder.GetSystemEditionSpecs())
        {
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var ef in spec.BuildFeatureValues(stubMap))
            {
                if (idToKey.TryGetValue(ef.FeatureId, out var key))
                {
                    values[key] = ef.Value;
                }
            }

            result.Add(
                new CatalogEditionItem(
                    spec.Name,
                    spec.DisplayNameEn,
                    spec.DisplayNameAr,
                    spec.TierLevel,
                    spec.Scope.ToString(),
                    values
                )
            );
        }

        return result;
    }

    private static List<CatalogMenuItem> DiscoverMenus(List<IModuleMenuProvider> providers)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var items = new List<CatalogMenuItem>();

        void Flatten(
            IReadOnlyList<MenuItemDefinition> defs,
            string workspaceKey,
            string? parentSlug
        )
        {
            foreach (var def in defs)
            {
                if (seen.Add(def.Slug))
                {
                    items.Add(
                        new CatalogMenuItem(
                            def.Slug,
                            workspaceKey,
                            parentSlug,
                            def.NameEn,
                            def.NameAr,
                            def.Route,
                            def.Icon,
                            def.SortOrder,
                            def.Resource,
                            def.FeatureFlag,
                            def.RequiresPlatformContext,
                            def.RequiresTenantContext,
                            def.RenamedFrom?.ToList() ?? []
                        )
                    );
                }

                if (def.Children is { Count: > 0 })
                {
                    Flatten(def.Children, workspaceKey, def.Slug);
                }
            }
        }

        foreach (var provider in providers)
        {
            Flatten(provider.GetMenuItems(), provider.Workspace.Key, null);
        }

        return items;
    }
}
