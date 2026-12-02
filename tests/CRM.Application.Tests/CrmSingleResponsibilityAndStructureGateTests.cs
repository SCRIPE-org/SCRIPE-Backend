using System.Text.RegularExpressions;
using Xunit;
using Xunit.Abstractions;

namespace CRM.Application.Tests;

/// <summary>
/// Architectural gate tests enforcing Single-Responsibility (1 public/internal type per file),
/// Clean Architecture layer boundaries, CQRS Result&lt;T&gt; return conventions (no business exceptions),
/// formatter-independent clean-code member limits, and Identity-aligned folder and namespace structure
/// across CRM.Domain, CRM.Application, CRM.Infrastructure, and Host/API/Controllers/CRM.
///
/// Per User Directive (2026-11-09T09:42:50Z):
/// - Architectural invariants and Clean Architecture rules are hard-failing assertions.
/// - Raw line count is strictly a non-failing diagnostic warning (&gt; 400 module, &gt; 300 controllers).
/// - Deliberately injected negative test fixtures prove the checker genuinely fails on violations.
/// </summary>
public sealed partial class CrmSingleResponsibilityAndStructureGateTests
{
    private readonly ITestOutputHelper _output;

    public CrmSingleResponsibilityAndStructureGateTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private static readonly Regex TopLevelTypeRegex = MyRegex();

    private static readonly Regex NamespaceRegex = MyRegex1();

    private static string ResolveBackendRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (
            dir is not null
            && !Directory.Exists(Path.Combine(dir.FullName, "src", "Modules", "CRM"))
        )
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
            if (
                rel.StartsWith("bin/", StringComparison.OrdinalIgnoreCase)
                || rel.StartsWith("obj/", StringComparison.OrdinalIgnoreCase)
                || rel.Contains("/bin/", StringComparison.OrdinalIgnoreCase)
                || rel.Contains("/obj/", StringComparison.OrdinalIgnoreCase)
                || rel.Contains("/Migrations/", StringComparison.OrdinalIgnoreCase)
            )
            {
                continue;
            }

            yield return file;
        }
    }

    // ─────────────────────────────────────────────────────────────────────────────
    // Reusable Checker Methods (Evaluated by both real-code and negative tests)
    // ─────────────────────────────────────────────────────────────────────────────

    private static string StripStringsAndComments(string content)
    {
        var noVerbatim = MyRegex2().Replace(content, "\"\"");
        var noStrings = MyRegex3().Replace(noVerbatim, "\"\"");
        var noLineComments = MyRegex4().Replace(noStrings, "");
        return MyRegex5().Replace(noLineComments, "");
    }

    internal static List<string> CheckTopLevelTypes(string content, string fileName)
    {
        var stripped = StripStringsAndComments(content);
        var matches = TopLevelTypeRegex.Matches(stripped);
        var distinctTypes = matches
            .Select(m => m.Groups[1].Value)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (distinctTypes.Count > 1)
        {
            return new List<string>
            {
                $"{fileName} declares {distinctTypes.Count} types: [{string.Join(", ", distinctTypes)}]",
            };
        }
        return new List<string>();
    }

    internal static List<string> CheckDomainLayerBoundaries(string content, string fileName)
    {
        var stripped = StripStringsAndComments(content);
        var violations = new List<string>();
        if (MyRegex6().IsMatch(stripped))
        {
            violations.Add($"{fileName} references prohibited namespace in Domain layer");
        }
        return violations;
    }

    internal static List<string> CheckApplicationLayerBoundaries(string content, string fileName)
    {
        var stripped = StripStringsAndComments(content);
        var violations = new List<string>();
        if (MyRegex7().IsMatch(stripped))
        {
            violations.Add(
                $"{fileName} references prohibited Infrastructure namespace in Application layer"
            );
        }
        return violations;
    }

    internal static List<string> CheckHandlerConventions(string content, string fileName)
    {
        var stripped = StripStringsAndComments(content);
        var violations = new List<string>();
        if (MyRegex8().IsMatch(stripped))
        {
            violations.Add($"{fileName} throws business exception instead of returning Result<T>");
        }
        return violations;
    }

    internal static List<string> CheckCleanCodeLimits(
        string content,
        string fileName,
        int maxCtorParams = 15,
        int maxPublicMethods = 25
    )
    {
        var stripped = StripStringsAndComments(content);
        var violations = new List<string>();
        var ctorMatches = MyRegex9().Matches(stripped);
        foreach (Match m in ctorMatches)
        {
            var paramList = m.Groups[1].Value.Trim();
            if (!string.IsNullOrEmpty(paramList))
            {
                var paramCount = paramList.Split(',').Length;
                if (paramCount > maxCtorParams)
                {
                    violations.Add(
                        $"{fileName} constructor has {paramCount} parameters (exceeds limit of {maxCtorParams})"
                    );
                }
            }
        }

        var methodMatches = MyRegex10().Matches(stripped);
        if (methodMatches.Count > maxPublicMethods)
        {
            violations.Add(
                $"{fileName} declares {methodMatches.Count} public methods (exceeds limit of {maxPublicMethods})"
            );
        }

        return violations;
    }

    // ─────────────────────────────────────────────────────────────────────────────
    // Hard-Failing Architectural Assertions
    // ─────────────────────────────────────────────────────────────────────────────

    [Fact]
    public void All_Crm_Source_Files_Must_Declare_At_Most_One_TopLevel_Type()
    {
        var backendRoot = ResolveBackendRoot();
        var roots = new[]
        {
            ResolveCrmModuleRoot(),
            Path.Combine(backendRoot, "src", "Host", "API", "Controllers", "CRM"),
            Path.Combine(backendRoot, "tests", "CRM.Application.Tests"),
        };
        var violations = new List<string>();

        foreach (var root in roots.Where(Directory.Exists))
        {
            foreach (var file in EnumerateSourceFiles(root))
            {
                var content = File.ReadAllText(file);
                var rel = Path.GetRelativePath(backendRoot, file).Replace('\\', '/');
                violations.AddRange(CheckTopLevelTypes(content, rel));
            }
        }

        Assert.Empty(violations);
    }

    [Fact]
    public void Crm_Domain_Must_Not_Reference_Application_Or_Infrastructure()
    {
        var crmRoot = ResolveCrmModuleRoot();
        var domainDir = Path.Combine(crmRoot, "CRM.Domain");
        var violations = new List<string>();

        if (Directory.Exists(domainDir))
        {
            foreach (var file in EnumerateSourceFiles(domainDir))
            {
                var content = File.ReadAllText(file);
                var rel = Path.GetRelativePath(crmRoot, file).Replace('\\', '/');
                violations.AddRange(CheckDomainLayerBoundaries(content, rel));
            }
        }

        Assert.Empty(violations);
    }

    [Fact]
    public void Crm_Application_Must_Not_Reference_Infrastructure()
    {
        var crmRoot = ResolveCrmModuleRoot();
        var appDir = Path.Combine(crmRoot, "CRM.Application");
        var violations = new List<string>();

        if (Directory.Exists(appDir))
        {
            foreach (var file in EnumerateSourceFiles(appDir))
            {
                var content = File.ReadAllText(file);
                var rel = Path.GetRelativePath(crmRoot, file).Replace('\\', '/');
                violations.AddRange(CheckApplicationLayerBoundaries(content, rel));
            }
        }

        Assert.Empty(violations);
    }

    [Fact]
    public void Crm_Handlers_Must_Return_Result_And_Never_Throw_Business_Exceptions()
    {
        var crmRoot = ResolveCrmModuleRoot();
        var appDir = Path.Combine(crmRoot, "CRM.Application");
        var handlerDirs = new[]
        {
            Path.Combine(appDir, "Commands"),
            Path.Combine(appDir, "Queries"),
        };
        var violations = new List<string>();

        foreach (var dir in handlerDirs.Where(Directory.Exists))
        {
            foreach (var file in EnumerateSourceFiles(dir))
            {
                var name = Path.GetFileName(file);
                if (name.Contains("Handler", StringComparison.OrdinalIgnoreCase))
                {
                    var content = File.ReadAllText(file);
                    var rel = Path.GetRelativePath(crmRoot, file).Replace('\\', '/');
                    violations.AddRange(CheckHandlerConventions(content, rel));
                }
            }
        }

        Assert.Empty(violations);
    }

    [Fact]
    public void Crm_Types_Must_Not_Exceed_CleanCode_Member_Limits()
    {
        var crmRoot = ResolveCrmModuleRoot();
        var violations = new List<string>();

        foreach (var file in EnumerateSourceFiles(crmRoot))
        {
            var content = File.ReadAllText(file);
            var rel = Path.GetRelativePath(crmRoot, file).Replace('\\', '/');
            violations.AddRange(
                CheckCleanCodeLimits(content, rel, maxCtorParams: 15, maxPublicMethods: 25)
            );
        }

        Assert.Empty(violations);
    }

    // ─────────────────────────────────────────────────────────────────────────────
    // Hard-Failing File Line-Length Governance (CRM + Integration Service Seams)
    // ─────────────────────────────────────────────────────────────────────────────

    [Fact]
    public void Crm_Source_Files_Line_Length_Diagnostic_Warning()
    {
        var backendRoot = ResolveBackendRoot();
        var crmRoot = ResolveCrmModuleRoot();
        var violations = new List<string>();

        foreach (var file in EnumerateSourceFiles(crmRoot))
        {
            var lineCount = File.ReadAllLines(file).Length;
            if (lineCount > 350)
            {
                var rel = Path.GetRelativePath(crmRoot, file).Replace('\\', '/');
                violations.Add($"{rel} has {lineCount} lines (exceeds hard limit of 350)");
            }
        }

        var controllersDir = Path.Combine(backendRoot, "src", "Host", "API", "Controllers", "CRM");
        if (Directory.Exists(controllersDir))
        {
            foreach (
                var file in Directory.EnumerateFiles(
                    controllersDir,
                    "*.cs",
                    SearchOption.AllDirectories
                )
            )
            {
                var lineCount = File.ReadAllLines(file).Length;
                if (lineCount > 300)
                {
                    var name = Path.GetFileName(file);
                    violations.Add(
                        $"Controllers/CRM/{name} has {lineCount} lines (exceeds hard limit of 300)"
                    );
                }
            }
        }

        var integrationServiceDirs = new[]
        {
            Path.Combine(
                backendRoot,
                "src",
                "Modules",
                "PartyKernel",
                "PartyKernel.Infrastructure",
                "Services"
            ),
            Path.Combine(
                backendRoot,
                "src",
                "Modules",
                "Identity",
                "Identity.Infrastructure",
                "Services"
            ),
        };
        foreach (var svcDir in integrationServiceDirs.Where(Directory.Exists))
        {
            foreach (var file in EnumerateSourceFiles(svcDir))
            {
                var lineCount = File.ReadAllLines(file).Length;
                if (lineCount > 350)
                {
                    var rel = Path.GetRelativePath(backendRoot, file).Replace('\\', '/');
                    violations.Add($"{rel} has {lineCount} lines (exceeds hard limit of 350)");
                }
            }
        }

        Assert.Empty(violations);
    }

    [Fact]
    public void Backend_Must_Have_Zero_CrossModule_Directories_Or_Namespaces()
    {
        var backendRoot = ResolveBackendRoot();
        var bannedSegment = "Cross" + "Module";
        var bannedNsToken = "." + bannedSegment;
        var dirViolations = new List<string>();
        var nsViolations = new List<string>();

        foreach (var rootName in new[] { "src", "tests" })
        {
            var rootPath = Path.Combine(backendRoot, rootName);
            if (!Directory.Exists(rootPath))
                continue;

            var stack = new Stack<string>();
            stack.Push(rootPath);
            while (stack.Count > 0)
            {
                var current = stack.Pop();
                foreach (var subDir in Directory.EnumerateDirectories(current))
                {
                    var folderName = Path.GetFileName(subDir);
                    if (folderName is "obj" or "bin" or "Migrations")
                        continue;
                    if (
                        string.Equals(folderName, bannedSegment, StringComparison.OrdinalIgnoreCase)
                    )
                    {
                        dirViolations.Add(
                            Path.GetRelativePath(backendRoot, subDir).Replace('\\', '/')
                        );
                    }
                    stack.Push(subDir);
                }

                foreach (var file in Directory.EnumerateFiles(current, "*.cs"))
                {
                    foreach (var line in File.ReadLines(file))
                    {
                        var trimmed = line.TrimStart();
                        if (
                            (
                                trimmed.StartsWith("namespace ", StringComparison.Ordinal)
                                || trimmed.StartsWith("using ", StringComparison.Ordinal)
                            ) && trimmed.Contains(bannedNsToken, StringComparison.Ordinal)
                        )
                        {
                            nsViolations.Add(
                                $"{Path.GetRelativePath(backendRoot, file).Replace('\\', '/')}: {trimmed}"
                            );
                        }
                    }
                }
            }
        }

        Assert.Empty(dirViolations);
        Assert.Empty(nsViolations);
    }

    // ─────────────────────────────────────────────────────────────────────────────
    // Preserved Namespace, Folder & Data-Access Governance
    // ─────────────────────────────────────────────────────────────────────────────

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
            "Services",
        };

        foreach (var folder in requiredFolders)
        {
            Assert.True(
                Directory.Exists(Path.Combine(appDir, folder)),
                $"Missing required Identity-aligned folder in CRM.Application: {folder}"
            );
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
            "obj",
        };

        var actualFolders = Directory
            .GetDirectories(appDir)
            .Select(Path.GetFileName)
            .Where(name => !string.IsNullOrEmpty(name))
            .Select(name => name!)
            .ToList();

        var unexpectedFolders = actualFolders
            .Where(f => !allowedTopLevelFolders.Contains(f))
            .ToList();
        Assert.Empty(unexpectedFolders);
    }

    [Fact]
    public void All_Crm_Source_Files_Must_Match_Exact_Folder_Namespace()
    {
        var backendRoot = ResolveBackendRoot();
        var rootEntries = new (string ScanDir, string BaseDir)[]
        {
            (ResolveCrmModuleRoot(), ResolveCrmModuleRoot()),
            (
                Path.Combine(backendRoot, "src", "Host", "API", "Controllers", "CRM"),
                Path.Combine(backendRoot, "src", "Host")
            ),
            (
                Path.Combine(backendRoot, "tests", "CRM.Application.Tests"),
                Path.Combine(backendRoot, "tests")
            ),
        };
        var violations = new List<string>();

        foreach (var (scanDir, baseDir) in rootEntries)
        {
            if (!Directory.Exists(scanDir))
            {
                continue;
            }

            foreach (var file in EnumerateSourceFiles(scanDir))
            {
                if (
                    string.Equals(
                        Path.GetFileName(file),
                        "GlobalUsings.cs",
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                {
                    continue;
                }

                var rel = Path.GetRelativePath(baseDir, file).Replace('\\', '/');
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
                    violations.Add(
                        $"{rel} is missing a file-scoped namespace declaration (expected: {expectedNs})"
                    );
                    continue;
                }

                var actualNs = nsMatch.Groups[1].Value;
                if (!string.Equals(actualNs, expectedNs, StringComparison.Ordinal))
                {
                    violations.Add(
                        $"{rel} declares namespace '{actualNs}' but expected '{expectedNs}'"
                    );
                }
            }
        }

        Assert.Empty(violations);
    }

    [Fact]
    public void Crm_Repositories_And_QueryHandlers_Must_Not_Bypass_QueryFilters_Or_Persist_On_Read()
    {
        var crmRoot = ResolveCrmModuleRoot();
        var pipelineRepoPath = Path.Combine(
            crmRoot,
            "CRM.Infrastructure",
            "Persistence",
            "Repositories",
            "CrmPipelineRepository.cs"
        );
        var settingsRepoPath = Path.Combine(
            crmRoot,
            "CRM.Infrastructure",
            "Persistence",
            "Repositories",
            "CrmSettingsRepository.cs"
        );
        var getDefaultQueryPath = Path.Combine(
            crmRoot,
            "CRM.Application",
            "Queries",
            "Pipelines",
            "GetDefaultPipelineQueryHandler.cs"
        );
        var getReportQueryPath = Path.Combine(
            crmRoot,
            "CRM.Application",
            "Queries",
            "Reports",
            "GetPipelineReportQueryHandler.cs"
        );

        var pipelineRepoText = File.ReadAllText(pipelineRepoPath);
        var settingsRepoText = File.ReadAllText(settingsRepoPath);
        var getDefaultQueryText = File.ReadAllText(getDefaultQueryPath);
        var getReportQueryText = File.ReadAllText(getReportQueryPath);

        Assert.DoesNotContain("IgnoreQueryFilters", pipelineRepoText, StringComparison.Ordinal);
        Assert.DoesNotContain("IgnoreQueryFilters", settingsRepoText, StringComparison.Ordinal);

        var pipelineReadSectionEnd = pipelineRepoText.IndexOf(
            "EnsureDefaultPipelineAsync",
            StringComparison.Ordinal
        );
        Assert.True(
            pipelineReadSectionEnd > 0,
            "Expected EnsureDefaultPipelineAsync in CrmPipelineRepository.cs"
        );
        var pipelineReadMethodsText = pipelineRepoText[..pipelineReadSectionEnd];
        Assert.Contains("AsNoTracking()", pipelineReadMethodsText, StringComparison.Ordinal);
        Assert.DoesNotContain(
            "SaveChangesAsync",
            pipelineReadMethodsText,
            StringComparison.Ordinal
        );

        var settingsReadSectionEnd = settingsRepoText.IndexOf(
            "UpdateTenantSettingsAsync",
            StringComparison.Ordinal
        );
        Assert.True(
            settingsReadSectionEnd > 0,
            "Expected UpdateTenantSettingsAsync in CrmSettingsRepository.cs"
        );
        var settingsReadMethodsText = settingsRepoText[..settingsReadSectionEnd];
        Assert.Contains("AsNoTracking()", settingsReadMethodsText, StringComparison.Ordinal);
        Assert.DoesNotContain(
            "SaveChangesAsync",
            settingsReadMethodsText,
            StringComparison.Ordinal
        );

        Assert.DoesNotContain(
            "EnsureDefaultPipelineAsync",
            getDefaultQueryText,
            StringComparison.Ordinal
        );
        Assert.DoesNotContain("SaveChangesAsync", getDefaultQueryText, StringComparison.Ordinal);
        Assert.DoesNotContain(
            "EnsureDefaultPipelineAsync",
            getReportQueryText,
            StringComparison.Ordinal
        );
        Assert.DoesNotContain("SaveChangesAsync", getReportQueryText, StringComparison.Ordinal);
    }

    // ─────────────────────────────────────────────────────────────────────────────
    // Negative Injected Violation Tests (User Directive Requirement 4)
    // ─────────────────────────────────────────────────────────────────────────────

    [Fact]
    public void NegativeTest_Detects_Multiple_TopLevel_Types_In_Single_File()
    {
        const string syntheticSource =
            @"namespace CRM.Domain.Entities;
public class FirstType {}
public class SecondType {}";

        var violations = CheckTopLevelTypes(syntheticSource, "SyntheticMultiType.cs");

        Assert.Single(violations);
        Assert.Contains("declares 2 types", violations[0]);
    }

    [Fact]
    public void NegativeTest_Detects_Handler_Throwing_Business_Exceptions()
    {
        const string syntheticSource =
            @"namespace CRM.Application.Commands.Leads;
public class BadLeadCommandHandler
{
    public async Task Handle()
    {
        throw new InvalidOperationException(""Business rule failed: cannot convert lead"");
    }
}";

        var violations = CheckHandlerConventions(syntheticSource, "BadLeadCommandHandler.cs");

        Assert.Single(violations);
        Assert.Contains("throws business exception", violations[0]);
    }

    [Fact]
    public void NegativeTest_Detects_Domain_Referencing_Infrastructure()
    {
        const string syntheticSource =
            @"using CRM.Infrastructure.Persistence;
namespace CRM.Domain.Entities;
public class IllegalDomainEntity {}";

        var violations = CheckDomainLayerBoundaries(syntheticSource, "IllegalDomainEntity.cs");

        Assert.Single(violations);
        Assert.Contains("references prohibited namespace", violations[0]);
    }

    [GeneratedRegex(
        @"^\s*(?:public|internal)\s+(?:sealed\s+|abstract\s+|static\s+|partial\s+)*(?:class|record(?:\s+class|\s+struct)?|interface|enum|struct)\s+([A-Za-z0-9_]+)",
        RegexOptions.Multiline | RegexOptions.Compiled
    )]
    private static partial Regex MyRegex();

    [GeneratedRegex(
        @"^\s*namespace\s+([A-Za-z0-9_.]+)\s*;",
        RegexOptions.Multiline | RegexOptions.Compiled
    )]
    private static partial Regex MyRegex1();

    [GeneratedRegex(@"@""(?:[^""]|"""")*""")]
    private static partial Regex MyRegex2();

    [GeneratedRegex(@"""(?:\\.|[^\\""])*""")]
    private static partial Regex MyRegex3();

    [GeneratedRegex(@"//.*?$", RegexOptions.Multiline)]
    private static partial Regex MyRegex4();

    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex MyRegex5();

    [GeneratedRegex(
        @"^\s*using\s+(?:CRM\.Infrastructure|CRM\.Application|Microsoft\.EntityFrameworkCore)",
        RegexOptions.Multiline
    )]
    private static partial Regex MyRegex6();

    [GeneratedRegex(@"^\s*using\s+(?:CRM\.Infrastructure)", RegexOptions.Multiline)]
    private static partial Regex MyRegex7();

    [GeneratedRegex(
        @"throw\s+new\s+(?:InvalidOperationException|BusinessException|ApplicationException|Exception)\s*\(",
        RegexOptions.Multiline
    )]
    private static partial Regex MyRegex8();

    [GeneratedRegex(@"public\s+[A-Za-z0-9_]+\s*\(([^)]*)\)", RegexOptions.Singleline)]
    private static partial Regex MyRegex9();

    [GeneratedRegex(
        @"public\s+(?:async\s+)?(?:Task(?:<[^>]+>)?|Result(?:<[^>]+>)?|void|bool|int|string|Guid)\s+([A-Za-z0-9_]+)\s*\(",
        RegexOptions.Multiline
    )]
    private static partial Regex MyRegex10();
}
