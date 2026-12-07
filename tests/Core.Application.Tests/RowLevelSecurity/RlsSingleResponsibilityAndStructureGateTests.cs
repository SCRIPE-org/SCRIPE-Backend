using System.Text.RegularExpressions;
using Xunit;
using Xunit.Abstractions;

namespace Core.Application.Tests.RowLevelSecurity;

/// <summary>
/// Architectural gate tests enforcing Single Responsibility (1 top-level type per file),
/// Clean Architecture layer boundaries, domain-first naming, and formatter-independent
/// clean-code member limits across <c>Core.Domain/RowLevelSecurity</c>,
/// <c>Core.Application/RowLevelSecurity</c>, and <c>Core.Infrastructure/RowLevelSecurity</c>.
/// Follows SCRIPE <c>scripe-quality</c> §5:
/// <list type="bullet">
///   <item>Hard-failing assertions: 1 top-level type/file, layer boundaries, member limits (&lt;= 15 ctor params, &lt;= 25 public methods), domain-first naming.</item>
///   <item>Non-failing diagnostic warnings: physical line count (&gt; 400 lines) reported to test output.</item>
///   <item>Negative self-tests prove the checker genuinely fails when violations are introduced.</item>
/// </list>
/// </summary>
public sealed partial class RlsSingleResponsibilityAndStructureGateTests
{
    private const int MaxConstructorParameters = 15;
    private const int MaxPublicMethodsPerType = 25;
    private const int RecommendedMaxLines = 400;

    private readonly ITestOutputHelper _output;

    public RlsSingleResponsibilityAndStructureGateTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void RowLevelSecurity_AllSourceFiles_EnforceOneTopLevelTypePerFile()
    {
        var violations = new List<string>();
        var files = EnumerateRlsSourceFiles().ToList();
        Assert.NotEmpty(files);

        foreach (var file in files)
        {
            var content = File.ReadAllText(file);
            var relPath = ToRelativePath(file);
            violations.AddRange(CheckTopLevelTypes(content, relPath));
        }

        Assert.True(
            violations.Count == 0,
            $"Multi-type RLS source files detected:{Environment.NewLine}{string.Join(Environment.NewLine, violations)}"
        );
    }

    [Fact]
    public void RowLevelSecurity_EnforcesCleanArchitectureLayerBoundaries()
    {
        var backendRoot = ResolveBackendRoot();
        var domainDir = Path.Combine(backendRoot, "src", "Core", "Core.Domain", "RowLevelSecurity");
        var appDir = Path.Combine(
            backendRoot,
            "src",
            "Core",
            "Core.Application",
            "RowLevelSecurity"
        );

        var violations = new List<string>();

        foreach (var file in EnumerateCsFiles(domainDir))
        {
            violations.AddRange(
                CheckDomainLayerBoundaries(File.ReadAllText(file), ToRelativePath(file))
            );
        }

        foreach (var file in EnumerateCsFiles(appDir))
        {
            violations.AddRange(
                CheckApplicationLayerBoundaries(File.ReadAllText(file), ToRelativePath(file))
            );
        }

        Assert.True(
            violations.Count == 0,
            $"Clean Architecture boundary violations detected:{Environment.NewLine}{string.Join(Environment.NewLine, violations)}"
        );
    }

    [Fact]
    public void RowLevelSecurity_AllSourceFiles_EnforceDomainFirstNaming_AndMemberLimits()
    {
        var violations = new List<string>();
        var lineWarnings = new List<string>();
        var files = EnumerateRlsSourceFiles().ToList();

        foreach (var file in files)
        {
            var relPath = ToRelativePath(file);
            var content = File.ReadAllText(file);
            var lineCount = File.ReadAllLines(file).Length;

            if (ProhibitedProcessNameRegex().IsMatch(Path.GetFileNameWithoutExtension(file)))
            {
                violations.Add($"{relPath} uses a prohibited ephemeral process/wave/phase name.");
            }

            violations.AddRange(CheckPublicMethodCount(content, relPath));
            violations.AddRange(CheckConstructorParameterCount(content, relPath));

            if (lineCount > RecommendedMaxLines)
            {
                lineWarnings.Add(
                    $"{relPath}: {lineCount} lines (recommended <= {RecommendedMaxLines})"
                );
            }
        }

        _output.WriteLine(
            $"Inspected {files.Count} RLS source files. Diagnostic line warnings (> {RecommendedMaxLines} lines): {lineWarnings.Count}."
        );
        foreach (var warn in lineWarnings)
        {
            _output.WriteLine($"  [WARN] {warn}");
        }

        Assert.True(
            violations.Count == 0,
            $"RLS structural/naming violations detected:{Environment.NewLine}{string.Join(Environment.NewLine, violations)}"
        );
    }

    [Fact]
    public void NegativeSelfTest_CheckersCatchMultiTypeAndLayerBoundaryViolations()
    {
        const string multiTypeSample = """
            namespace Sample;
            public sealed class FirstType { }
            public sealed record SecondType(string Value);
            """;
        Assert.NotEmpty(CheckTopLevelTypes(multiTypeSample, "FakeMultiType.cs"));

        const string domainInfraLeakSample = """
            using Microsoft.EntityFrameworkCore;
            namespace Core.Domain.RowLevelSecurity;
            public sealed class LeakingDomainType { }
            """;
        Assert.NotEmpty(CheckDomainLayerBoundaries(domainInfraLeakSample, "LeakingDomainType.cs"));

        const string appInfraLeakSample = """
            using Core.Infrastructure.RowLevelSecurity;
            namespace Core.Application.RowLevelSecurity;
            public sealed class LeakingAppType { }
            """;
        Assert.NotEmpty(CheckApplicationLayerBoundaries(appInfraLeakSample, "LeakingAppType.cs"));
    }

    internal static List<string> CheckTopLevelTypes(string content, string fileName)
    {
        var stripped = StripStringsAndComments(content);
        var distinctTypes = TopLevelTypeRegex()
            .Matches(stripped)
            .Select(m => m.Groups[1].Value)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        return distinctTypes.Count > 1
            ?
            [
                $"{fileName} declares {distinctTypes.Count} top-level types: [{string.Join(", ", distinctTypes)}]",
            ]
            : [];
    }

    internal static List<string> CheckDomainLayerBoundaries(string content, string fileName)
    {
        var stripped = StripStringsAndComments(content);
        return ProhibitedDomainImportRegex().IsMatch(stripped)
            ?
            [
                $"{fileName} references prohibited Application/Infrastructure/EF/Web namespace in Core.Domain.",
            ]
            : [];
    }

    internal static List<string> CheckApplicationLayerBoundaries(string content, string fileName)
    {
        var stripped = StripStringsAndComments(content);
        return ProhibitedApplicationImportRegex().IsMatch(stripped)
            ?
            [
                $"{fileName} references prohibited Infrastructure/EF/Web namespace in Core.Application.",
            ]
            : [];
    }

    private static List<string> CheckPublicMethodCount(string content, string fileName)
    {
        var stripped = StripStringsAndComments(content);
        var count = PublicMethodRegex().Matches(stripped).Count;
        return count > MaxPublicMethodsPerType
            ? [$"{fileName} exposes {count} public methods (max {MaxPublicMethodsPerType})."]
            : [];
    }

    private static List<string> CheckConstructorParameterCount(string content, string fileName)
    {
        var stripped = StripStringsAndComments(content);
        var violations = new List<string>();
        var typeMatch = TopLevelTypeRegex().Match(stripped);
        if (!typeMatch.Success)
            return violations;

        var typeName = typeMatch.Groups[1].Value;
        var ctorRegex = new Regex(
            $@"^\s*(?:public|internal)\s+{Regex.Escape(typeName)}\s*\(([^)]*)\)",
            RegexOptions.Multiline
        );

        foreach (Match match in ctorRegex.Matches(stripped))
        {
            var paramList = match.Groups[1].Value.Trim();
            if (string.IsNullOrEmpty(paramList))
                continue;

            var paramCount = CountTopLevelParameters(paramList);
            if (paramCount > MaxConstructorParameters)
            {
                violations.Add(
                    $"{fileName} constructor '{typeName}' has {paramCount} parameters (max {MaxConstructorParameters})."
                );
            }
        }

        return violations;
    }

    private static int CountTopLevelParameters(string paramList)
    {
        var depth = 0;
        var count = 1;
        foreach (var ch in paramList)
        {
            if (ch is '<' or '(' or '[')
                depth++;
            else if (ch is '>' or ')' or ']')
                depth--;
            else if (ch == ',' && depth == 0)
                count++;
        }

        return count;
    }

    private static string StripStringsAndComments(string content)
    {
        var noRaw = RawStringLiteralRegex().Replace(content, "\"\"");
        var noVerbatim = VerbatimStringRegex().Replace(noRaw, "\"\"");
        var noStrings = RegularStringRegex().Replace(noVerbatim, "\"\"");
        var noLineComments = LineCommentRegex().Replace(noStrings, string.Empty);
        return BlockCommentRegex().Replace(noLineComments, string.Empty);
    }

    private static IEnumerable<string> EnumerateRlsSourceFiles()
    {
        var backendRoot = ResolveBackendRoot();
        string[] roots =
        [
            Path.Combine(backendRoot, "src", "Core", "Core.Domain", "RowLevelSecurity"),
            Path.Combine(backendRoot, "src", "Core", "Core.Application", "RowLevelSecurity"),
            Path.Combine(backendRoot, "src", "Core", "Core.Infrastructure", "RowLevelSecurity"),
        ];

        return roots.SelectMany(EnumerateCsFiles);
    }

    private static IEnumerable<string> EnumerateCsFiles(string dir)
    {
        if (!Directory.Exists(dir))
            return [];

        return Directory
            .EnumerateFiles(dir, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains("\\bin\\", StringComparison.OrdinalIgnoreCase))
            .Where(f => !f.Contains("\\obj\\", StringComparison.OrdinalIgnoreCase))
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase);
    }

    private static string ResolveBackendRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (
            dir is not null
            && !Directory.Exists(Path.Combine(dir.FullName, "src", "Core", "Core.Infrastructure"))
        )
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return dir!.FullName;
    }

    private static string ToRelativePath(string fullPath) =>
        Path.GetRelativePath(ResolveBackendRoot(), fullPath).Replace('\\', '/');

    [GeneratedRegex(
        @"^(?:public|internal)\s+(?:sealed\s+|abstract\s+|static\s+|readonly\s+)*(?:partial\s+)?(?:class|record(?:\s+struct|\s+class)?|struct|interface|enum)\s+(\w+)",
        RegexOptions.Multiline
    )]
    private static partial Regex TopLevelTypeRegex();

    [GeneratedRegex(
        @"^\s*using\s+(?:Core\.Application|Core\.Infrastructure|Microsoft\.EntityFrameworkCore|Microsoft\.AspNetCore|Npgsql|Microsoft\.Data\.SqlClient|Oracle\.ManagedDataAccess)\b",
        RegexOptions.Multiline
    )]
    private static partial Regex ProhibitedDomainImportRegex();

    [GeneratedRegex(
        @"^\s*using\s+(?:Core\.Infrastructure|Microsoft\.EntityFrameworkCore|Microsoft\.AspNetCore|Npgsql|Microsoft\.Data\.SqlClient|Oracle\.ManagedDataAccess)\b",
        RegexOptions.Multiline
    )]
    private static partial Regex ProhibitedApplicationImportRegex();

    [GeneratedRegex(@"(?i)(?:^|[^a-z])(?:wave\d+|phase[a-z0-9]|sprint\d+|ticket\d+|milestone\d+)")]
    private static partial Regex ProhibitedProcessNameRegex();

    [GeneratedRegex(
        @"^\s{4}public\s+(?:static\s+|async\s+|override\s+|virtual\s+)*(?!class\b|record\b|struct\b|interface\b|enum\b|readonly\b|const\b)[\w<>\?\[\],\.\(\)\s]+\s+\w+\s*\(",
        RegexOptions.Multiline
    )]
    private static partial Regex PublicMethodRegex();

    [GeneratedRegex("\"\"\"[\\s\\S]*?\"\"\"")]
    private static partial Regex RawStringLiteralRegex();

    [GeneratedRegex(@"@""(?:""""|[^""])*""")]
    private static partial Regex VerbatimStringRegex();

    [GeneratedRegex(@"""(?:\\.|[^""\\])*""")]
    private static partial Regex RegularStringRegex();

    [GeneratedRegex(@"//[^\r\n]*")]
    private static partial Regex LineCommentRegex();

    [GeneratedRegex(@"/\*[\s\S]*?\*/")]
    private static partial Regex BlockCommentRegex();
}
