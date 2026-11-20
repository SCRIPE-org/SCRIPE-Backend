using System.Text.RegularExpressions;
using AstraFlow.Assertions;

namespace Core.Application.Tests;

/// <summary>
/// Stage 2.4: cross-module generalization of
/// <c>Entitlements.Application.Tests.PluginsFeatureEnforcementCatalogParityTests</c>
/// (which remains, scoped to Plugins only, as the original proof of this mechanism).
/// Every feature/quota key ANY module actually enforces at runtime — via
/// <c>IFeatureChecker.GetLimitAsync</c>, <c>IFeatureChecker.IsEnabledAsync</c>, or
/// <c>IRequireFeature.RequiredFeatureName</c> — must be declared in one of that module's
/// own <c>IModuleFeatureProvider</c> catalogs.
///
/// <c>FeatureChecker.GetLimitAsync</c> silently falls back to -1 (unlimited) when a key
/// resolves to null, so an enforced-but-undeclared key is a silent "unlimited for every
/// tenant on every edition" bug (F-09's exact shape) — not a build error. This is the
/// opposite direction from <c>ProviderSeederParityTests</c>, which only checks that every
/// *declared* key is seeded in every edition, not that every *enforced* key is declared.
///
/// Modules are discovered from the <c>src/Modules/</c> directory itself via
/// <see cref="ModuleDirectories"/> (one xUnit Theory case per module folder found at test
/// run time), not a hand-kept list — a new module folder is picked up automatically the
/// next time this test runs, with no list to forget to update.
///
/// Both enforcement and declaration are found by scanning module SOURCE TEXT (not
/// reflection/instantiation), matching the original Plugins-scoped test's approach exactly:
/// this also catches keys enforced in plain classes that are awkward to construct via
/// DI-free reflection (e.g. a sandbox/executor class), and catches declared keys without
/// needing to instantiate a provider whose constructor might require dependencies. A
/// module's own provider file(s) are identified by scanning for an
/// <c>IModuleFeatureProvider</c> implementation, not a fixed file name — Entitlements has
/// two provider classes (<c>EntitlementsFeatureProvider</c> and
/// <c>SportsOperationsPacksFeatureProvider</c>), and a name-based convention would miss the
/// second one.
///
/// Declared keys are collected REPO-WIDE (every module's provider files), not just from
/// the enforcing module's own directory — the first version of this test compared each
/// module only against its own catalog and found 3 false positives: <c>Venue.Enabled</c>/
/// <c>Venue.MaxFacilities</c>/<c>Venue.MaxBookableResources</c> are enforced in
/// FacilityOperations/ResourceSchedulingBooking but legitimately declared in Entitlements'
/// <c>SportsOperationsPacksFeatureProvider</c> (a cross-module "pack" concept — Venue spans
/// both modules by product design), and <c>Tenancy.MaxRetailEditions</c>/
/// <c>Tenancy.RetailerEditions</c> are enforced in Entitlements but declared in Identity's
/// provider. Both are real, intentional cross-module declarations, not bugs — so the
/// correct invariant is "every enforced key is declared SOMEWHERE," not "declared in the
/// same module that enforces it."
/// </summary>
public sealed partial class AllModulesFeatureEnforcementCatalogParityTests
{
    private static readonly Regex GetLimitCall = MyRegex();

    private static readonly Regex IsEnabledCall = MyRegex1();

    private static readonly Regex RequiredFeatureNameProperty = MyRegex2();

    private static readonly Regex CatalogEntry = MyRegex3();

    private static readonly Regex ProviderClassDeclaration = MyRegex4();

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (
            dir is not null
            && !File.Exists(Path.Combine(dir.FullName, "SCRIPE-Backend.slnx"))
            && !File.Exists(Path.Combine(dir.FullName, "SCRIPE-Backend.slnx"))
        )
        {
            dir = dir.Parent;
        }

        if (dir is null)
        {
            throw new InvalidOperationException(
                "Could not locate SCRIPE-Backend.slnx or SCRIPE-Backend.slnx by walking up from the test assembly's "
                    + $"base directory ({AppContext.BaseDirectory})."
            );
        }

        return dir.FullName;
    }

    public static TheoryData<string> ModuleDirectories()
    {
        var repoRoot = FindRepoRoot();
        var modulesRoot = Path.Combine(repoRoot, "src", "Modules");
        var data = new TheoryData<string>();
        foreach (var dir in Directory.GetDirectories(modulesRoot).OrderBy(d => d))
        {
            data.Add(Path.GetFileName(dir));
        }
        return data;
    }

    /// <summary>
    /// Every key declared by ANY module's <see cref="IModuleFeatureProvider"/> catalog(s),
    /// repo-wide. Computed once (static field, not per-Theory-iteration) since it does not
    /// depend on which module is currently under test — see the class doc comment for why
    /// this must be repo-wide rather than per-module.
    /// </summary>
    private static readonly Lazy<HashSet<string>> AllDeclaredKeysRepoWide = new(() =>
    {
        var repoRoot = FindRepoRoot();
        var modulesRoot = Path.Combine(repoRoot, "src", "Modules");
        var declared = new HashSet<string>();

        foreach (var file in Directory.GetFiles(modulesRoot, "*.cs", SearchOption.AllDirectories))
        {
            if (
                file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                || file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
            )
                continue;

            var text = File.ReadAllText(file);
            if (!ProviderClassDeclaration.IsMatch(text))
                continue;

            foreach (Match m in CatalogEntry.Matches(text))
            {
                declared.Add(m.Groups[1].Value);
            }
        }

        return declared;
    });

    [Theory]
    [MemberData(nameof(ModuleDirectories))]
    public void AllEnforcedFeatureKeys_MustBeDeclaredInSomeModulesProviderCatalog(string moduleName)
    {
        var repoRoot = FindRepoRoot();
        var moduleDir = Path.Combine(repoRoot, "src", "Modules", moduleName);

        Directory.Exists(moduleDir).Should().BeTrue();

        var enforcedKeys = new Dictionary<string, string>(); // key -> "file:line" of first occurrence

        foreach (var file in Directory.GetFiles(moduleDir, "*.cs", SearchOption.AllDirectories))
        {
            if (
                file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                || file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
            )
                continue;

            var text = File.ReadAllText(file);

            // Skip this module's own provider file(s): a catalog entry's display-name/
            // description string could coincidentally contain something that looks like a
            // GetLimitAsync/IsEnabledAsync call in a doc comment, and there is nothing to
            // enforce inside a provider file itself anyway.
            if (ProviderClassDeclaration.IsMatch(text))
                continue;

            CollectKeys(text, GetLimitCall, file, enforcedKeys);
            CollectKeys(text, IsEnabledCall, file, enforcedKeys);
            CollectKeys(text, RequiredFeatureNameProperty, file, enforcedKeys);
        }

        // A module with no enforcement calls at all (e.g. FacilityOperations/
        // ResourceSchedulingBooking's own directories, once their Venue.* enforcement is
        // excluded — see class doc comment) trivially passes.
        if (enforcedKeys.Count == 0)
        {
            return;
        }

        var declaredKeys = AllDeclaredKeysRepoWide.Value;
        var missing = enforcedKeys
            .Keys.Where(k => !declaredKeys.Contains(k))
            .OrderBy(k => k)
            .ToList();

        missing
            .Should()
            .BeEmpty(
                $"every feature/quota key enforced by {moduleName} module code (GetLimitAsync/"
                    + "IsEnabledAsync/IRequireFeature) must be declared in SOME module's "
                    + "IModuleFeatureProvider catalog — otherwise FeatureChecker silently falls "
                    + "back to -1 (unlimited) for every tenant on every edition. Missing: "
                    + string.Join(
                        ", ",
                        missing.Select(k => $"{k} (first seen at {enforcedKeys[k]})")
                    )
            );
    }

    private static void CollectKeys(
        string text,
        Regex regex,
        string file,
        Dictionary<string, string> sink
    )
    {
        foreach (Match m in regex.Matches(text))
        {
            var key = m.Groups[1].Value;
            if (!sink.ContainsKey(key))
            {
                var line = CountLines(text, m.Index);
                sink[key] = $"{Path.GetFileName(file)}:{line}";
            }
        }
    }

    private static int CountLines(string text, int index)
    {
        var line = 1;
        for (var i = 0; i < index; i++)
        {
            if (text[i] == '\n')
                line++;
        }
        return line;
    }

    [GeneratedRegex(@"GetLimitAsync\s*\(\s*[^,]+,\s*""([^""]+)""", RegexOptions.Compiled)]
    private static partial Regex MyRegex();

    [GeneratedRegex(@"IsEnabledAsync\s*\(\s*[^,]+,\s*""([^""]+)""", RegexOptions.Compiled)]
    private static partial Regex MyRegex1();

    [GeneratedRegex(@"RequiredFeatureName\s*=>\s*""([^""]+)""", RegexOptions.Compiled)]
    private static partial Regex MyRegex2();

    [GeneratedRegex(@"new\(\s*(?:Key:\s*)?""([^""]+)""", RegexOptions.Compiled)]
    private static partial Regex MyRegex3();

    [GeneratedRegex(@"class\s+\w+\s*:\s*[^{]*\bIModuleFeatureProvider\b", RegexOptions.Compiled)]
    private static partial Regex MyRegex4();
}
