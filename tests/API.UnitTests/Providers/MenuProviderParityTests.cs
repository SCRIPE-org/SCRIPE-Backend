using System.Reflection;
using AstraFlow.Assertions;
using Core.Application.Abstractions.Seeding;
using Identity.Infrastructure.Persistence.Seeding;

namespace API.UnitTests.Providers;

public sealed class MenuProviderParityTests
{
    private static IReadOnlyList<IModuleMenuProvider> DiscoverAllMenuProviders()
    {
        var assemblies = DiscoverMonorepoAssemblies();
        return assemblies
            .SelectMany(a => a.GetTypes())
            .Where(t =>
                t is { IsClass: true, IsAbstract: false }
                && typeof(IModuleMenuProvider).IsAssignableFrom(t)
                && t.GetConstructor(Type.EmptyTypes) is not null
            )
            .OrderBy(t => t.FullName, StringComparer.Ordinal)
            .Select(t => (IModuleMenuProvider)Activator.CreateInstance(t)!)
            .ToList();
    }

    private static IReadOnlyList<IModulePermissionProvider> DiscoverAllPermissionProviders()
    {
        var assemblies = DiscoverMonorepoAssemblies();
        return assemblies
            .SelectMany(a => a.GetTypes())
            .Where(t =>
                t is { IsClass: true, IsAbstract: false }
                && typeof(IModulePermissionProvider).IsAssignableFrom(t)
                && t.GetConstructor(Type.EmptyTypes) is not null
            )
            .OrderBy(t => t.FullName, StringComparer.Ordinal)
            .Select(t => (IModulePermissionProvider)Activator.CreateInstance(t)!)
            .ToList();
    }

    private static IReadOnlyList<Assembly> DiscoverMonorepoAssemblies()
    {
        var root = typeof(global::API.Extensions.ModuleRegistration).Assembly;
        var loaded = new Dictionary<string, Assembly>(StringComparer.OrdinalIgnoreCase)
        {
            [root.GetName().Name!] = root,
        };

        var queue = new Queue<Assembly>();
        queue.Enqueue(root);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            foreach (var reference in current.GetReferencedAssemblies())
            {
                if (
                    reference.Name is null
                    || loaded.ContainsKey(reference.Name)
                    || reference.Name.StartsWith("System", StringComparison.OrdinalIgnoreCase)
                    || reference.Name.StartsWith("Microsoft", StringComparison.OrdinalIgnoreCase)
                    || reference.Name.StartsWith("AstraFlow", StringComparison.OrdinalIgnoreCase)
                )
                {
                    continue;
                }

                try
                {
                    var asm = Assembly.Load(reference);
                    loaded[reference.Name] = asm;
                    queue.Enqueue(asm);
                }
                catch
                {
                    // Ignore non-module runtime assemblies
                }
            }
        }

        return loaded.Values.ToList();
    }

    private static IEnumerable<MenuItemDefinition> Flatten(IEnumerable<MenuItemDefinition> items)
    {
        foreach (var item in items)
        {
            yield return item;
            if (item.Children is { Count: > 0 })
            {
                foreach (var child in Flatten(item.Children))
                {
                    yield return child;
                }
            }
        }
    }

    private static string? NormalizeRoute(string? route)
    {
        if (string.IsNullOrWhiteSpace(route))
        {
            return null;
        }

        var trimmed = route.Trim();
        if (trimmed == "#")
        {
            return null;
        }

        if (!trimmed.StartsWith('/'))
        {
            trimmed = "/" + trimmed;
        }

        return trimmed.Length > 1 ? trimmed.TrimEnd('/').ToLowerInvariant() : "/";
    }

    private static HashSet<string> CollectRegisteredPermissions()
    {
        var permissions = DiscoverAllPermissionProviders()
            .SelectMany(p => p.GetPermissions())
            .Select(p => $"{p.Resource.Trim()}.{p.Action.Trim()}")
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return permissions;
    }

    private static bool IsTokenBackedByCatalog(string token, IReadOnlySet<string> catalog) =>
        catalog.Contains(token)
        || catalog.Contains($"{token}.view")
        || catalog.Contains($"{token}.read");

    [Fact]
    public void AllModuleMenuProviders_EveryHomeRouteAndPlatformHomeRoute_IsBackedByDeclaredMenuItemInSameWorkspace()
    {
        var providers = DiscoverAllMenuProviders();
        providers.Count.Should().BeGreaterThanOrEqualTo(15);

        var routesByWorkspace = providers
            .GroupBy(p => p.Workspace.Key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g =>
                    g.SelectMany(p => Flatten(p.GetMenuItems()))
                        .Select(i => NormalizeRoute(i.Route))
                        .Where(r => r is not null)
                        .Select(r => r!)
                        .ToHashSet(StringComparer.OrdinalIgnoreCase),
                StringComparer.OrdinalIgnoreCase
            );

        var unbacked = new List<string>();
        foreach (var provider in providers)
        {
            var ws = provider.Workspace;
            routesByWorkspace.TryGetValue(ws.Key, out var wsRoutes);
            wsRoutes ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            var home = NormalizeRoute(ws.HomeRoute);
            if (home is not null && !wsRoutes.Contains(home))
            {
                unbacked.Add(
                    $"{provider.ModuleName} ({ws.Key}): HomeRoute '{home}' has no matching MenuItem route"
                );
            }

            var platformHome = NormalizeRoute(ws.PlatformHomeRoute);
            if (platformHome is not null && !wsRoutes.Contains(platformHome))
            {
                unbacked.Add(
                    $"{provider.ModuleName} ({ws.Key}): PlatformHomeRoute '{platformHome}' has no matching MenuItem route"
                );
            }
        }

        if (unbacked.Count > 0)
        {
            Assert.Fail(string.Join(Environment.NewLine, unbacked));
        }
    }

    [Fact]
    public void AllModuleMenuProviders_NoDuplicateSlugsAcrossMonorepo()
    {
        var providers = DiscoverAllMenuProviders();
        var seen = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var duplicates = new List<string>();

        foreach (var provider in providers)
        {
            foreach (var item in Flatten(provider.GetMenuItems()))
            {
                if (!seen.TryAdd(item.Slug, $"{provider.ModuleName} ({provider.Workspace.Key})"))
                {
                    duplicates.Add(
                        $"Slug '{item.Slug}' declared by both {seen[item.Slug]} and {provider.ModuleName} ({provider.Workspace.Key})"
                    );
                }
            }
        }

        if (duplicates.Count > 0)
        {
            Assert.Fail(string.Join(Environment.NewLine, duplicates));
        }
    }

    [Fact]
    public void AllModuleMenuProviders_SharedWorkspaceDefinitions_MatchCanonicalStructureAndResolveDeterministically()
    {
        var providers = DiscoverAllMenuProviders();
        var mismatches = new List<string>();

        foreach (
            var group in providers.GroupBy(p => p.Workspace.Key, StringComparer.OrdinalIgnoreCase)
        )
        {
            var list = group.ToList();
            if (list.Count <= 1)
            {
                continue;
            }

            var baseline = list[0];
            foreach (var other in list.Skip(1))
            {
                if (
                    !string.Equals(
                        NormalizeRoute(baseline.Workspace.HomeRoute),
                        NormalizeRoute(other.Workspace.HomeRoute),
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                {
                    mismatches.Add(
                        $"Key '{group.Key}': HomeRoute mismatch between {baseline.ModuleName} ('{baseline.Workspace.HomeRoute}') and {other.ModuleName} ('{other.Workspace.HomeRoute}')"
                    );
                }

                if (
                    !string.Equals(
                        NormalizeRoute(baseline.Workspace.PlatformHomeRoute),
                        NormalizeRoute(other.Workspace.PlatformHomeRoute),
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                {
                    mismatches.Add(
                        $"Key '{group.Key}': PlatformHomeRoute mismatch between {baseline.ModuleName} ('{baseline.Workspace.PlatformHomeRoute}') and {other.ModuleName} ('{other.Workspace.PlatformHomeRoute}')"
                    );
                }

                if (baseline.Workspace.Type != other.Workspace.Type)
                {
                    mismatches.Add(
                        $"Key '{group.Key}': Type mismatch between {baseline.ModuleName} and {other.ModuleName}"
                    );
                }

                if (baseline.Workspace.ContextScope != other.Workspace.ContextScope)
                {
                    mismatches.Add(
                        $"Key '{group.Key}': ContextScope mismatch between {baseline.ModuleName} and {other.ModuleName}"
                    );
                }

                if (
                    !string.Equals(
                        baseline.Workspace.FeatureFlag,
                        other.Workspace.FeatureFlag,
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                {
                    mismatches.Add(
                        $"Key '{group.Key}': FeatureFlag mismatch between {baseline.ModuleName} ('{baseline.Workspace.FeatureFlag}') and {other.ModuleName} ('{other.Workspace.FeatureFlag}')"
                    );
                }

                if (
                    !string.Equals(
                        baseline.Workspace.RequiredPermission,
                        other.Workspace.RequiredPermission,
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                {
                    mismatches.Add(
                        $"Key '{group.Key}': RequiredPermission mismatch between {baseline.ModuleName} ('{baseline.Workspace.RequiredPermission}') and {other.ModuleName} ('{other.Workspace.RequiredPermission}')"
                    );
                }
            }
        }

        if (mismatches.Count > 0)
        {
            Assert.Fail(string.Join(Environment.NewLine, mismatches));
        }

        var forward = WorkspaceSeeder.ResolveCanonicalDefinitions(providers);
        var reversed = WorkspaceSeeder.ResolveCanonicalDefinitions(providers.Reverse());
        reversed.Should().BeEquivalentTo(forward);

        var venue = forward.Single(w => w.Key == "venue");
        venue.FeatureFlag.Should().Be("Venue.Enabled");

        var hrms = forward.Single(w => w.Key == "hrms");
        hrms.HomeRoute.Should().Be("/hrms");
    }

    [Fact]
    public void AllModuleMenuProviders_EveryReferencedResourceAndWorkspacePermission_ResolvesAgainstPermissionCatalog()
    {
        var providers = DiscoverAllMenuProviders();
        var catalog = CollectRegisteredPermissions();
        catalog.Count.Should().BeGreaterThan(50);

        var unresolved = new List<string>();
        foreach (var provider in providers)
        {
            var ws = provider.Workspace;
            if (
                !string.IsNullOrWhiteSpace(ws.RequiredPermission)
                && !catalog.Contains(ws.RequiredPermission.Trim())
            )
            {
                unresolved.Add(
                    $"Workspace '{ws.Key}' ({provider.ModuleName}): RequiredPermission '{ws.RequiredPermission}' not found in any IModulePermissionProvider"
                );
            }

            foreach (var item in Flatten(provider.GetMenuItems()))
            {
                if (string.IsNullOrWhiteSpace(item.Resource))
                {
                    continue;
                }

                var orBranches = item.Resource.Split(
                    '|',
                    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                );
                foreach (var branch in orBranches)
                {
                    var andTokens = branch.Split(
                        ['&', '+'],
                        StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                    );
                    foreach (var token in andTokens)
                    {
                        if (!IsTokenBackedByCatalog(token, catalog))
                        {
                            unresolved.Add(
                                $"MenuItem '{item.Slug}' ({provider.ModuleName}, route '{item.Route}'): resource token '{token}' not backed by any registered permission ({token}, {token}.view, or {token}.read)"
                            );
                        }
                    }
                }
            }
        }

        if (unresolved.Count > 0)
        {
            Assert.Fail(string.Join(Environment.NewLine, unresolved));
        }
    }

    [Fact]
    public void VenueAndHrmsMenuProviders_HaveExpectedWave1ParityFixes()
    {
        var providers = DiscoverAllMenuProviders();

        var venueProvider = providers.Single(p => p.ModuleName == "Venue");
        var venueItems = Flatten(venueProvider.GetMenuItems()).ToList();
        var bookingCreate = venueItems.Single(i => i.Slug == "venue-booking-create");
        bookingCreate.Resource.Should().Be("reservations.create");

        var hrmsProviders = providers
            .Where(p => string.Equals(p.Workspace.Key, "hrms", StringComparison.OrdinalIgnoreCase))
            .ToList();
        hrmsProviders.Should().NotBeEmpty();
        foreach (var hp in hrmsProviders)
        {
            hp.Workspace.HomeRoute.Should().Be("/hrms");
        }
    }

    private static IReadOnlyList<IModuleFeatureProvider> DiscoverAllFeatureProviders()
    {
        var assemblies = DiscoverMonorepoAssemblies();
        return assemblies
            .SelectMany(a => a.GetTypes())
            .Where(t =>
                t is { IsClass: true, IsAbstract: false }
                && typeof(IModuleFeatureProvider).IsAssignableFrom(t)
                && t.GetConstructor(Type.EmptyTypes) is not null
            )
            .OrderBy(t => t.FullName, StringComparer.Ordinal)
            .Select(t => (IModuleFeatureProvider)Activator.CreateInstance(t)!)
            .ToList();
    }

    private static void ValidateContextChain(
        string providerName,
        WorkspaceDefinition ws,
        IReadOnlyList<MenuItemDefinition> items,
        bool ancestorTenant,
        bool ancestorPlatform,
        List<string> violations
    )
    {
        foreach (var item in items)
        {
            var effectiveTenant =
                ws.ContextScope == WorkspaceContextScope.TenantOnly
                || ancestorTenant
                || item.RequiresTenantContext;
            var effectivePlatform =
                ws.ContextScope == WorkspaceContextScope.PlatformOnly
                || ancestorPlatform
                || item.RequiresPlatformContext;

            if (effectiveTenant && effectivePlatform)
            {
                violations.Add(
                    $"{providerName} ({ws.Key}): MenuItem '{item.Slug}' has contradictory TenantOnly/PlatformOnly context requirements across workspace/ancestor/item chain"
                );
            }

            if (item.Children is { Count: > 0 })
            {
                ValidateContextChain(
                    providerName,
                    ws,
                    item.Children,
                    effectiveTenant,
                    effectivePlatform,
                    violations
                );
            }
        }
    }

    [Fact]
    public void AllModuleMenuProviders_NoDuplicateNormalizedRoutesAcrossMonorepo()
    {
        var providers = DiscoverAllMenuProviders();
        var seen = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var duplicates = new List<string>();

        foreach (var provider in providers)
        {
            foreach (var item in Flatten(provider.GetMenuItems()))
            {
                var route = NormalizeRoute(item.Route);
                if (route is null)
                {
                    continue;
                }

                if (
                    !seen.TryAdd(
                        route,
                        $"{provider.ModuleName}/{item.Slug} ({provider.Workspace.Key})"
                    )
                )
                {
                    duplicates.Add(
                        $"Route '{route}' declared by both {seen[route]} and {provider.ModuleName}/{item.Slug} ({provider.Workspace.Key})"
                    );
                }
            }
        }

        if (duplicates.Count > 0)
        {
            Assert.Fail(string.Join(Environment.NewLine, duplicates));
        }
    }

    [Fact]
    public void AllModuleMenuProviders_EveryFeatureFlagResolvesAgainstFeatureCatalog()
    {
        var providers = DiscoverAllMenuProviders();
        var catalog = DiscoverAllFeatureProviders()
            .SelectMany(p => p.GetFeatures())
            .Select(f => f.Key.Trim())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        catalog.Count.Should().BeGreaterThan(50);

        var unresolved = new List<string>();
        foreach (var provider in providers)
        {
            var ws = provider.Workspace;
            if (
                !string.IsNullOrWhiteSpace(ws.FeatureFlag)
                && !catalog.Contains(ws.FeatureFlag.Trim())
            )
            {
                unresolved.Add(
                    $"Workspace '{ws.Key}' ({provider.ModuleName}): FeatureFlag '{ws.FeatureFlag}' not found in any IModuleFeatureProvider"
                );
            }

            foreach (var item in Flatten(provider.GetMenuItems()))
            {
                if (
                    !string.IsNullOrWhiteSpace(item.FeatureFlag)
                    && !catalog.Contains(item.FeatureFlag.Trim())
                )
                {
                    unresolved.Add(
                        $"MenuItem '{item.Slug}' ({provider.ModuleName}): FeatureFlag '{item.FeatureFlag}' not found in any IModuleFeatureProvider"
                    );
                }
            }
        }

        if (unresolved.Count > 0)
        {
            Assert.Fail(string.Join(Environment.NewLine, unresolved));
        }
    }

    [Fact]
    public void AllModuleMenuProviders_ContextFlagsMatchWorkspaceScopeAndAncestors()
    {
        var providers = DiscoverAllMenuProviders();
        var violations = new List<string>();

        foreach (var provider in providers)
        {
            ValidateContextChain(
                provider.ModuleName,
                provider.Workspace,
                provider.GetMenuItems(),
                ancestorTenant: false,
                ancestorPlatform: false,
                violations
            );
        }

        if (violations.Count > 0)
        {
            Assert.Fail(string.Join(Environment.NewLine, violations));
        }
    }

    [Fact]
    public void AllModuleMenuProviders_RoutesAndLabelsFollowCanonicalContract()
    {
        var retiredRoutes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "/customization/menus",
            "/customization/menus/customize",
            "/customization/themes",
            "/customization/gallery",
            "/hrms/jobs",
            "/hrms/staff-members",
        };
        var providers = DiscoverAllMenuProviders();
        var violations = new List<string>();

        foreach (var provider in providers)
        {
            foreach (var item in Flatten(provider.GetMenuItems()))
            {
                if (
                    string.IsNullOrWhiteSpace(item.NameEn) || string.IsNullOrWhiteSpace(item.NameAr)
                )
                {
                    violations.Add(
                        $"{provider.ModuleName}/{item.Slug}: missing bilingual EN/AR label"
                    );
                }

                if (string.IsNullOrWhiteSpace(item.Icon))
                {
                    violations.Add($"{provider.ModuleName}/{item.Slug}: missing Icon");
                }

                if (item.Route is null)
                {
                    continue;
                }

                var raw = item.Route.Trim();
                if (raw == "#")
                {
                    continue;
                }

                if (!raw.StartsWith('/') || raw.Contains('?') || raw.Contains('#'))
                {
                    violations.Add(
                        $"{provider.ModuleName}/{item.Slug}: route '{item.Route}' must start with '/' and omit query/hash"
                    );
                }

                if (raw.Length > 1 && raw.EndsWith('/'))
                {
                    violations.Add(
                        $"{provider.ModuleName}/{item.Slug}: route '{item.Route}' must not end with a trailing slash"
                    );
                }

                var normalized = NormalizeRoute(raw);
                if (normalized is not null && retiredRoutes.Contains(normalized))
                {
                    violations.Add(
                        $"{provider.ModuleName}/{item.Slug}: references retired/deadlocked route '{normalized}'"
                    );
                }
            }
        }

        if (violations.Count > 0)
        {
            Assert.Fail(string.Join(Environment.NewLine, violations));
        }
    }

    [Fact]
    public void WorkManagementMenuProvider_IsDecoupledFromHrmsWorkspace()
    {
        var providers = DiscoverAllMenuProviders();
        var wm = providers.Single(p => p.ModuleName == "WorkManagement");

        wm.Workspace.Key.Should().Be("work-management");
        wm.Workspace.Type.Should().Be(WorkspaceType.Module);
        wm.Workspace.ContextScope.Should().Be(WorkspaceContextScope.TenantOnly);
        wm.Workspace.FeatureFlag.Should().Be("WorkManagement.Access");
        wm.Workspace.HomeRoute.Should().Be("/work-items");

        var hrms = providers.Where(p =>
            string.Equals(p.Workspace.Key, "hrms", StringComparison.OrdinalIgnoreCase)
        );
        hrms.Select(p => p.ModuleName).Should().NotContain("WorkManagement");
    }
}
