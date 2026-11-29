using System.Text.RegularExpressions;
using AstraFlow.Assertions;

namespace Entitlements.Application.Tests;

/// <summary>
/// Stage 2.4-scoped regression (Plugins module): every feature/quota key the Plugins module
/// actually enforces at runtime — via <c>IFeatureChecker.GetLimitAsync</c>,
/// <c>IFeatureChecker.IsEnabledAsync</c>, or <c>IRequireFeature.RequiredFeatureName</c> — must be
/// declared in some <c>IModuleFeatureProvider</c> catalog.
///
/// <c>FeatureChecker.GetLimitAsync</c> silently falls back to -1 (unlimited) when a key resolves
/// to null, so an enforced-but-undeclared key is a silent "unlimited for every tenant on every
/// edition" bug (F-09) — not a build error. Nothing else in the suite catches this direction:
/// the existing ProviderSeederParityTests only checks that every *declared* key is seeded, not
/// that every *enforced* key is declared. This test reads module SOURCE TEXT (via grep-style
/// regexes) rather than reflecting over command instances, so it also catches keys enforced in
/// code paths that are awkward to instantiate via reflection (e.g. PluginSandbox, a plain class).
///
/// A broader cross-module version of this check is separate future work; this test is
/// intentionally scoped to the Plugins module only.
/// </summary>
public sealed partial class PluginsFeatureEnforcementCatalogParityTests
{
    private static readonly Regex GetLimitCall = MyRegex();

    private static readonly Regex IsEnabledCall = MyRegex1();

    private static readonly Regex RequiredFeatureNameProperty = MyRegex2();

    private static readonly Regex CatalogEntry = MyRegex3();

    [Fact]
    public void AllEnforcedPluginsFeatureKeys_MustBeDeclaredInPluginsFeatureProviderCatalog()
    {
        var repoRoot = RepoSourceLocator.FindRepoRoot();
        var pluginsModuleDir = Path.Combine(repoRoot, "src", "Modules", "Plugins");

        Directory.Exists(pluginsModuleDir).Should().BeTrue();

        var enforcedKeys = new Dictionary<string, string>(); // key -> "file:line" of first occurrence

        foreach (
            var file in Directory.GetFiles(pluginsModuleDir, "*.cs", SearchOption.AllDirectories)
        )
        {
            if (
                file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                || file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
            )
                continue;

            var text = File.ReadAllText(file);
            CollectKeys(text, GetLimitCall, file, enforcedKeys);
            CollectKeys(text, IsEnabledCall, file, enforcedKeys);
            CollectKeys(text, RequiredFeatureNameProperty, file, enforcedKeys);
        }

        enforcedKeys
            .Should()
            .NotBeEmpty(
                "the scan should find at least the known GetLimitAsync/IRequireFeature call sites"
            );

        var providerPath = Path.Combine(
            pluginsModuleDir,
            "Plugins.Infrastructure",
            "Providers",
            "PluginsFeatureProvider.cs"
        );
        var providerText = File.ReadAllText(providerPath);
        var declaredKeys = CatalogEntry
            .Matches(providerText)
            .Select(m => m.Groups[1].Value)
            .ToHashSet();

        declaredKeys
            .Should()
            .NotBeEmpty("PluginsFeatureProvider should declare at least one feature");

        var missing = enforcedKeys
            .Keys.Where(k => !declaredKeys.Contains(k))
            .OrderBy(k => k)
            .ToList();

        missing
            .Should()
            .BeEmpty(
                "every feature/quota key enforced by Plugins module code (GetLimitAsync/"
                    + "IsEnabledAsync/IRequireFeature) must be declared in PluginsFeatureProvider's "
                    + "catalog — otherwise FeatureChecker silently falls back to -1 (unlimited) for "
                    + $"every tenant on every edition. Missing: "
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

    [GeneratedRegex(@"new\(\s*""([^""]+)""", RegexOptions.Compiled)]
    private static partial Regex MyRegex3();
}
