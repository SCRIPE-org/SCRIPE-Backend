using System.Text.RegularExpressions;
using Xunit;

namespace CRM.Application.Tests;

/// <summary>
/// Architectural gate tests enforcing Single-Responsibility (1 public/internal type per file),
/// &lt;= 300 lines per module file (&lt;= 250 lines per controller), and Identity-aligned folder and namespace structure
/// across CRM.Domain, CRM.Application, CRM.Infrastructure, and Host/API/Controllers/CRM.
/// </summary>
public sealed class CrmSingleResponsibilityAndStructureGateTests
{
    private static readonly Regex TopLevelTypeRegex = new(
        @"^\s*(?:public|internal)\s+(?:sealed\s+|abstract\s+|static\s+|partial\s+)*(?:class|record(?:\s+class|\s+struct)?|interface|enum|struct)\s+([A-Za-z0-9_]+)",
        RegexOptions.Multiline | RegexOptions.Compiled);

    private static readonly Regex NamespaceRegex = new(
        @"^\s*namespace\s+([A-Za-z0-9_.]+)\s*;",
        RegexOptions.Multiline | RegexOptions.Compiled);

    private static string ResolveBackendRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "Modules", "CRM")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return dir!.FullName;
    }

    private static string ResolveCrmModuleRoot() =>
        Path.Combine(ResolveBackendRoot(), "src", "Modules", "CRM");

    private static IEnumerable<string> EnumerateSourceFiles(string root)
    {
        foreach (var file in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(root, file).Replace('\\', '/');
            if (rel.Contains("/bin/", StringComparison.OrdinalIgnoreCase) ||
                rel.Contains("/obj/", StringComparison.OrdinalIgnoreCase) ||
                rel.Contains("/Migrations/", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            yield return file;
        }
    }

    [Fact]
    public void All_Crm_Source_Files_Must_Declare_At_Most_One_TopLevel_Type()
    {
        var crmRoot = ResolveCrmModuleRoot();
        var violations = new List<string>();

        foreach (var file in EnumerateSourceFiles(crmRoot))
        {
            var content = File.ReadAllText(file);
            var matches = TopLevelTypeRegex.Matches(content);
            var distinctTypes = matches.Select(m => m.Groups[1].Value).Distinct(StringComparer.Ordinal).ToList();
            if (distinctTypes.Count > 1)
            {
                var rel = Path.GetRelativePath(crmRoot, file).Replace('\\', '/');
                violations.Add($"{rel} declares {distinctTypes.Count} types: [{string.Join(", ", distinctTypes)}]");
            }
        }

        Assert.Empty(violations);
    }

    [Fact]
    public void All_Crm_Source_Files_Must_Be_At_Most_300_Lines_And_Controllers_At_Most_250_Lines()
    {
        var crmRoot = ResolveCrmModuleRoot();
        var violations = new List<string>();

        foreach (var file in EnumerateSourceFiles(crmRoot))
        {
            var lineCount = File.ReadAllLines(file).Length;
            if (lineCount > 300)
            {
                var rel = Path.GetRelativePath(crmRoot, file).Replace('\\', '/');
                violations.Add($"{rel} has {lineCount} lines (must be <= 300)");
            }
        }

        var controllersDir = Path.Combine(ResolveBackendRoot(), "src", "Host", "API", "Controllers", "CRM");
        if (Directory.Exists(controllersDir))
        {
            foreach (var file in Directory.EnumerateFiles(controllersDir, "*.cs", SearchOption.AllDirectories))
            {
                var lineCount = File.ReadAllLines(file).Length;
                if (lineCount > 250)
                {
                    var name = Path.GetFileName(file);
                    violations.Add($"Controllers/CRM/{name} has {lineCount} lines (must be <= 250)");
                }
            }
        }

        Assert.Empty(violations);
    }

    [Fact]
    public void Crm_Application_Must_Follow_Identity_Aligned_Folder_Structure()
    {
        var crmRoot = ResolveCrmModuleRoot();
        var appDir = Path.Combine(crmRoot, "CRM.Application");

        var requiredFolders = new[]
        {
            "Abstractions",
            "Commands",
            "DTOs",
            "Mapping",
            "Queries",
            "Services"
        };

        foreach (var folder in requiredFolders)
        {
            Assert.True(
                Directory.Exists(Path.Combine(appDir, folder)),
                $"Missing required Identity-aligned folder in CRM.Application: {folder}");
        }

        var allowedTopLevelFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Abstractions",
            "Authorization",
            "Commands",
            "Common",
            "DTOs",
            "Mapping",
            "Permissions",
            "Queries",
            "Resources",
            "Services",
            "bin",
            "obj"
        };

        var actualFolders = Directory.GetDirectories(appDir)
            .Select(Path.GetFileName)
            .Where(name => !string.IsNullOrEmpty(name))
            .Select(name => name!)
            .ToList();

        var unexpectedFolders = actualFolders.Where(f => !allowedTopLevelFolders.Contains(f)).ToList();
        Assert.Empty(unexpectedFolders);
    }

    [Fact]
    public void All_Crm_Source_Files_Must_Match_Exact_Folder_Namespace()
    {
        var crmRoot = ResolveCrmModuleRoot();
        var violations = new List<string>();

        foreach (var file in EnumerateSourceFiles(crmRoot))
        {
            if (string.Equals(Path.GetFileName(file), "GlobalUsings.cs", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var rel = Path.GetRelativePath(crmRoot, file).Replace('\\', '/');
            var parts = rel.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2)
            {
                continue;
            }

            var expectedNs = string.Join(".", parts.Take(parts.Length - 1));
            var content = File.ReadAllText(file);
            var nsMatch = NamespaceRegex.Match(content);
            if (!nsMatch.Success)
            {
                violations.Add($"{rel} is missing a file-scoped namespace declaration (expected: {expectedNs})");
                continue;
            }

            var actualNs = nsMatch.Groups[1].Value;
            if (!string.Equals(actualNs, expectedNs, StringComparison.Ordinal))
            {
                violations.Add($"{rel} declares namespace '{actualNs}' but expected '{expectedNs}'");
            }
        }

        Assert.Empty(violations);
    }
}
