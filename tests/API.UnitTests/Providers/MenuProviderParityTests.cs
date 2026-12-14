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
}
