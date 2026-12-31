using System.Text.RegularExpressions;
using AstraFlow.Assertions;

namespace Core.Application.Tests;

/// <summary>
/// Stage 2.3: permission enforcement/declaration parity, the same shape of check as
/// <see cref="AllModulesFeatureEnforcementCatalogParityTests"/> (Stage 2.4) but for
/// permissions instead of feature/quota keys.
///
/// Every permission string enforced at runtime via <c>[PermissionRequired("resource.action")]</c>
/// on a controller action must be declared in some module's <c>IModulePermissionProvider</c>
/// catalog (the natural key is <c>$"{Resource}.{Action}"</c> — confirmed from
/// <c>Identity.Infrastructure/Persistence/Seeding/PermissionSeeder.cs</c>, which is the sole
/// place that turns <c>PermissionDefinition</c> records into seeded rows). An enforced-but-
/// undeclared permission means no role can ever be granted it — every user is locked out of
/// that action forever, a silent availability bug the opposite shape of F-09's silent
/// unlimited-quota bug, but the same root cause: a declaration catalog silently out of sync
/// with what code actually checks at runtime.
///
/// Enforcement lives on controllers (<c>src/Host/API/Controllers/**/*.cs</c>) since
/// <c>[PermissionRequired]</c> is an ASP.NET authorization attribute — a different directory
/// tree from Stage 2.4's <c>src/Modules/</c> scan, where feature/quota checks live in
/// Application-layer handler code instead. Declaration still lives in
/// <c>src/Modules/&lt;Module&gt;.Infrastructure/Providers/*PermissionProvider.cs</c>, exactly
/// mirroring Stage 2.4's <c>IModuleFeatureProvider</c> pattern.
///
/// Declared keys are collected repo-wide, not per-module, applying Stage 2.4's lesson
/// proactively rather than re-discovering the same false-positive class: a permission
/// enforced by one module's controller and declared in a different module's provider is a
/// legitimate cross-module ownership choice, not a defect, so the correct invariant is
/// "declared somewhere," not "declared by the enforcing module."
/// </summary>
public sealed partial class AllControllersPermissionEnforcementCatalogParityTests
{
    private static readonly Regex PermissionRequiredCall = MyRegex();

    private static readonly Regex BelongsToModule = MyRegex1();

    /// <summary>
    /// Matches a PermissionDefinition catalog entry in EITHER style found across this
    /// codebase's provider files: named arguments
    /// (<c>new(Resource: "x", Action: "y", ...)</c>, e.g.
    /// FacilityOperationsPermissionProvider.cs), positional
    /// (<c>new PermissionDefinition("x", "y", ...)</c>, e.g. IdentityPermissionProvider.cs,
    /// which is the CTOR's own declared parameter order: Resource then Action), or the
    /// local <c>Perm("x", "y", ...)</c> helper used in partial provider files such as
    /// HrmsPermissionProvider.Contracting.cs. The optional
    /// "Resource:"/"Action:" label groups simply match zero characters in the positional
    /// case, landing both styles' captures on the same two string literals either way. A
    /// first version of this regex only matched the named style and produced a false
    /// "every Identity/Marketplace/Entitlements/Communication/System/Customization
    /// permission is undeclared" result — investigated by reading
    /// IdentityPermissionProvider.cs directly rather than trusting the test's own output.
    /// </summary>
    private static readonly Regex CatalogEntry = MyRegex2();

    private static readonly Regex ProviderClassDeclaration = MyRegex3();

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

    [Fact]
    public void AllEnforcedPermissions_MustBeDeclaredInSomeModulesProviderCatalog()
    {
        var repoRoot = FindRepoRoot();
        var controllersRoot = Path.Combine(repoRoot, "src", "Host", "API", "Controllers");
        var modulesRoot = Path.Combine(repoRoot, "src", "Modules");

        Directory.Exists(controllersRoot).Should().BeTrue();
        Directory.Exists(modulesRoot).Should().BeTrue();

        var declared = new HashSet<string>();
        foreach (var file in Directory.GetFiles(modulesRoot, "*.cs", SearchOption.AllDirectories))
        {
            if (IsBinOrObj(file))
                continue;

            var text = File.ReadAllText(file);
            if (!ProviderClassDeclaration.IsMatch(text))
                continue;

            foreach (Match m in CatalogEntry.Matches(text))
            {
                declared.Add($"{m.Groups[1].Value}.{m.Groups[2].Value}");
            }
        }

        declared
            .Should()
            .NotBeEmpty("expected at least one IModulePermissionProvider catalog entry repo-wide");

        var enforced = new Dictionary<string, List<string>>(); // "resource.action" -> ["Module/File.cs:line", ...]
        foreach (
            var file in Directory.GetFiles(controllersRoot, "*.cs", SearchOption.AllDirectories)
        )
        {
            if (IsBinOrObj(file))
                continue;

            var text = File.ReadAllText(file);
            var moduleMatch = BelongsToModule.Match(text);
            var module = moduleMatch.Success ? moduleMatch.Groups[1].Value : "?";

            foreach (Match m in PermissionRequiredCall.Matches(text))
            {
                var permission = m.Groups[1].Value;
                var line = CountLines(text, m.Index);
                if (!enforced.TryGetValue(permission, out var sites))
                {
                    sites = new List<string>();
                    enforced[permission] = sites;
                }
                sites.Add($"{module}/{Path.GetFileName(file)}:{line}");
            }
        }

        enforced.Should().NotBeEmpty("expected at least one [PermissionRequired] usage repo-wide");

        var missing = enforced.Keys.Where(k => !declared.Contains(k)).OrderBy(k => k).ToList();

        missing
            .Should()
            .BeEmpty(
                "every permission enforced via [PermissionRequired] must be declared in SOME module's "
                    + "IModulePermissionProvider catalog — otherwise no role can ever be granted it, "
                    + "permanently locking every user out of that action. Missing: "
                    + string.Join(
                        ", ",
                        missing.Select(k => $"{k} (used at {string.Join(", ", enforced[k])})")
                    )
            );
    }

    private static bool IsBinOrObj(string file) =>
        file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
        || file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}");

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

    [GeneratedRegex(@"\[PermissionRequired\(\s*""([^""]+)""\s*\)\]", RegexOptions.Compiled)]
    private static partial Regex MyRegex();

    [GeneratedRegex(@"\[BelongsToModule\(\s*""([^""]+)""\s*\)\]", RegexOptions.Compiled)]
    private static partial Regex MyRegex1();

    [GeneratedRegex(
        @"(?:new(?:\s+PermissionDefinition)?|Perm)\s*\(\s*(?:Resource:\s*)?""([^""]+)""\s*,\s*(?:Action:\s*)?""([^""]+)""",
        RegexOptions.Compiled
    )]
    private static partial Regex MyRegex2();

    [GeneratedRegex(
        @"class\s+\w+\s*:\s*[^{]*\bIModulePermissionProvider\b|class\s+\w*PermissionProvider\b",
        RegexOptions.Compiled
    )]
    private static partial Regex MyRegex3();
}
