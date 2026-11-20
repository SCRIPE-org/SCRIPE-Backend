using System.Collections.Immutable;
using System.Reflection;
using System.Xml.Linq;
using AstraFlow.Assertions;
using AstraFlow.Mapper;
using AstraFlow.Security;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Xunit;

namespace Core.Application.Tests.Diagnostics;

/// <summary>
/// Verifies compile-time Roslyn diagnostics in the centrally pinned AstraFlow packages:
/// 1. AFM001 (AstraFlowExecutableMapperGenerator):
///    - Emits compile-time Error when destination has sensitive properties (e.g. PasswordHash).
///    - Emits compile-time Error when destination is a positional record or non-supported shape.
///    - Compiles with 0 AFM001 diagnostics for valid flat classes with identical scalar properties.
/// 2. AFAN0302 (AstraFlowAnalyzer):
///    - Emits Warning when IMapper.Map is called inside an IQueryable.Select query expression tree.
///    - Does NOT emit AFAN0302 when IMapper.Map is called on an in-memory collection (IEnumerable.Select).
/// </summary>
public sealed class AstraFlowRoslynDiagnosticsTests
{
    private static readonly string NugetPackagesRoot =
        Environment.GetEnvironmentVariable("NUGET_PACKAGES")
        ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".nuget",
            "packages"
        );

    private static readonly string GeneratorsDllPath = GetAnalyzerPackagePath(
        "AstraFlow.Generators",
        "AstraFlow.Generators.dll"
    );

    private static readonly string AnalyzersDllPath = GetAnalyzerPackagePath(
        "AstraFlow.Analyzers",
        "AstraFlow.Analyzers.dll"
    );

    private static string GetAnalyzerPackagePath(string packageName, string assemblyName)
    {
        var backendRoot = Path.GetFullPath(
            Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..")
        );
        var propsPath = Path.Combine(backendRoot, "Directory.Packages.props");
        var version = XDocument
            .Load(propsPath)
            .Descendants("PackageVersion")
            .Single(element =>
                string.Equals(
                    element.Attribute("Include")?.Value,
                    packageName,
                    StringComparison.Ordinal
                )
            )
            .Attribute("Version")
            ?.Value;

        if (string.IsNullOrWhiteSpace(version))
        {
            throw new InvalidOperationException(
                $"No central package version was found for {packageName}."
            );
        }

        return Path.Combine(
            NugetPackagesRoot,
            packageName.ToLowerInvariant(),
            version,
            "analyzers",
            "dotnet",
            "cs",
            assemblyName
        );
    }

    private static readonly MetadataReference[] BaseReferences =
    [
        MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
        MetadataReference.CreateFromFile(typeof(Enumerable).Assembly.Location),
        MetadataReference.CreateFromFile(typeof(IQueryable).Assembly.Location),
        MetadataReference.CreateFromFile(typeof(AstraGenerateMappingAttribute).Assembly.Location),
        MetadataReference.CreateFromFile(typeof(AstraFlowSensitiveDataPolicy).Assembly.Location),
        MetadataReference.CreateFromFile(Assembly.Load("System.Runtime").Location),
        MetadataReference.CreateFromFile(Assembly.Load("System.Collections").Location),
        MetadataReference.CreateFromFile(Assembly.Load("System.Linq.Expressions").Location),
        MetadataReference.CreateFromFile(Assembly.Load("System.Linq.Queryable").Location),
    ];

    private static IIncrementalGenerator CreateMapperGenerator()
    {
        var asm = Assembly.LoadFrom(GeneratorsDllPath);
        var type =
            asm.GetType("AstraFlow.Generators.AstraFlowExecutableMapperGenerator")
            ?? throw new InvalidOperationException(
                "AstraFlowExecutableMapperGenerator type not found in DLL."
            );
        return (IIncrementalGenerator)Activator.CreateInstance(type)!;
    }

    private static DiagnosticAnalyzer CreateAstraFlowAnalyzer()
    {
        var asm = Assembly.LoadFrom(AnalyzersDllPath);
        var type =
            asm.GetType("AstraFlow.Analyzers.AstraFlowAnalyzerFoundationAnalyzer")
            ?? throw new InvalidOperationException(
                "AstraFlowAnalyzerFoundationAnalyzer type not found in DLL."
            );
        return (DiagnosticAnalyzer)Activator.CreateInstance(type)!;
    }

    // ══════════════════════════════════════════════════════════════════════
    // 1. AFM001 DIAGNOSTICS TESTS (AstraFlow.Generators)
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public void AFM001_WhenDestinationHasSensitiveProperty_EmitsErrorDiagnostic()
    {
        const string source = """
            using AstraFlow.Mapper;

            namespace TestSuite;

            public class UserEntity
            {
                public string Id { get; set; } = string.Empty;
                public string Username { get; set; } = string.Empty;
                public string PasswordHash { get; set; } = string.Empty;
            }

            public class UserDto
            {
                public string Id { get; set; } = string.Empty;
                public string Username { get; set; } = string.Empty;
                public string PasswordHash { get; set; } = string.Empty;
            }

            public static partial class UserMaps
            {
                [AstraGenerateMapping]
                public static partial UserDto ToDto(UserEntity entity);
            }
            """;

        var syntaxTree = CSharpSyntaxTree.ParseText(source);
        var compilation = CSharpCompilation.Create(
            "TestCompilation_AFM001_Sensitive",
            [syntaxTree],
            BaseReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
        );

        var generator = CreateMapperGenerator();
        GeneratorDriver driver = CSharpGeneratorDriver.Create(generator);

        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out _, out var diagnostics);

        var afm001 = diagnostics.FirstOrDefault(d => d.Id == "AFM001");
        afm001.Should().NotBeNull();
        afm001!.Severity.Should().Be(DiagnosticSeverity.Error);
        afm001
            .GetMessage()
            .Should()
            .Contain("sensitive members cannot be copied by generated mappings");
    }

    [Fact]
    public void AFM001_WhenDestinationIsPositionalRecord_EmitsErrorDiagnostic()
    {
        const string source = """
            using AstraFlow.Mapper;

            namespace TestSuite;

            public class CourtEntity
            {
                public string Name { get; set; } = string.Empty;
            }

            public sealed record CourtRecordDto(string Name);

            public static partial class CourtMaps
            {
                [AstraGenerateMapping]
                public static partial CourtRecordDto ToDto(CourtEntity entity);
            }
            """;

        var syntaxTree = CSharpSyntaxTree.ParseText(source);
        var compilation = CSharpCompilation.Create(
            "TestCompilation_AFM001_Record",
            [syntaxTree],
            BaseReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
        );

        var generator = CreateMapperGenerator();
        GeneratorDriver driver = CSharpGeneratorDriver.Create(generator);

        driver.RunGeneratorsAndUpdateCompilation(compilation, out _, out var diagnostics);

        var afm001 = diagnostics.FirstOrDefault(d => d.Id == "AFM001");
        afm001.Should().NotBeNull();
        afm001!.Severity.Should().Be(DiagnosticSeverity.Error);
    }

    [Fact]
    public void AFM001_WhenSourceHasInheritedProperty_GeneratesMappingWithoutDiagnostic()
    {
        const string source = """
            using AstraFlow.Mapper;

            namespace TestSuite;

            public class BaseEntity
            {
                public string Id { get; set; } = string.Empty;
            }

            public class CourtEntity : BaseEntity
            {
                public string Name { get; set; } = string.Empty;
            }

            public class CourtDto
            {
                public string Id { get; set; } = string.Empty;
                public string Name { get; set; } = string.Empty;
            }

            public static partial class CourtMaps
            {
                [AstraGenerateMapping]
                public static partial CourtDto ToDto(CourtEntity entity);
            }
            """;

        var syntaxTree = CSharpSyntaxTree.ParseText(source);
        var compilation = CSharpCompilation.Create(
            "TestCompilation_AFM001_Inheritance",
            [syntaxTree],
            BaseReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
        );

        var generator = CreateMapperGenerator();
        GeneratorDriver driver = CSharpGeneratorDriver.Create(generator);

        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out _, out var diagnostics);

        diagnostics
            .Where(diagnostic => diagnostic.Id == "AFM001")
            .Should()
            .BeEmpty("AstraFlow 2.4.7 maps public scalar properties inherited by the source type.");

        driver
            .GetRunResult()
            .GeneratedTrees.Select(tree => tree.ToString())
            .Should()
            .Contain(source => source.Contains("entity.Id", StringComparison.Ordinal));
    }

    [Fact]
    public void AFM001_WhenFlatClassesWithValidScalars_CompilesWithZeroDiagnostics()
    {
        const string source = """
            using AstraFlow.Mapper;

            namespace TestSuite;

            public class CourtEntity
            {
                public string Name { get; set; } = string.Empty;
                public int Capacity { get; set; }
                public bool IsIndoor { get; set; }
            }

            public class CourtDto
            {
                public string Name { get; set; } = string.Empty;
                public int Capacity { get; set; }
                public bool IsIndoor { get; set; }
            }

            public static partial class CourtMaps
            {
                [AstraGenerateMapping]
                public static partial CourtDto ToDto(CourtEntity entity);
            }
            """;

        var syntaxTree = CSharpSyntaxTree.ParseText(source);
        var compilation = CSharpCompilation.Create(
            "TestCompilation_AFM001_Valid",
            [syntaxTree],
            BaseReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
        );

        var generator = CreateMapperGenerator();
        GeneratorDriver driver = CSharpGeneratorDriver.Create(generator);

        driver.RunGeneratorsAndUpdateCompilation(compilation, out _, out var diagnostics);

        diagnostics
            .Where(d => d.Id == "AFM001")
            .Should()
            .BeEmpty("Valid flat models must produce 0 AFM001 diagnostics.");
    }

    // ══════════════════════════════════════════════════════════════════════
    // 2. AFAN0302 DIAGNOSTICS TESTS (AstraFlow.Analyzers)
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task AFAN0302_WhenMapperMapIsCalledInsideQueryableSelect_EmitsWarningDiagnostic()
    {
        const string source = """
            using System.Collections.Generic;
            using System.Linq;
            using AstraFlow.Mapper;

            namespace TestSuite;

            public class User
            {
                public string Name { get; set; } = string.Empty;
            }

            public class UserDto
            {
                public string Name { get; set; } = string.Empty;
            }

            public class QueryService
            {
                public List<UserDto> BadQuerySelect(IQueryable<User> query, IMapper mapper)
                {
                    return query.Select(u => mapper.Map<UserDto>(u)).ToList();
                }
            }
            """;

        var syntaxTree = CSharpSyntaxTree.ParseText(source);
        var compilation = CSharpCompilation.Create(
            "TestCompilation_AFAN0302_Warning",
            [syntaxTree],
            BaseReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
        );

        var analyzer = CreateAstraFlowAnalyzer();
        var compilationWithAnalyzers = compilation.WithAnalyzers(ImmutableArray.Create(analyzer));

        var diagnostics = await compilationWithAnalyzers.GetAnalyzerDiagnosticsAsync();

        var afan0302 = diagnostics.FirstOrDefault(d => d.Id == "AFAN0302");
        afan0302.Should().NotBeNull();
        afan0302!.Severity.Should().Be(DiagnosticSeverity.Warning);
        afan0302.GetMessage().Should().Contain("inside a query projection expression");
    }

    [Fact]
    public async Task AFAN0302_WhenMapperMapIsCalledOnInMemoryEnumerable_DoesNotEmitDiagnostic()
    {
        const string source = """
            using System.Collections.Generic;
            using System.Linq;
            using AstraFlow.Mapper;

            namespace TestSuite;

            public class User
            {
                public string Name { get; set; } = string.Empty;
            }

            public class UserDto
            {
                public string Name { get; set; } = string.Empty;
            }

            public class QueryService
            {
                public List<UserDto> SafeInMemorySelect(IEnumerable<User> materializedList, IMapper mapper)
                {
                    return materializedList.Select(u => mapper.Map<UserDto>(u)).ToList();
                }
            }
            """;

        var syntaxTree = CSharpSyntaxTree.ParseText(source);
        var compilation = CSharpCompilation.Create(
            "TestCompilation_AFAN0302_Clean",
            [syntaxTree],
            BaseReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
        );

        var analyzer = CreateAstraFlowAnalyzer();
        var compilationWithAnalyzers = compilation.WithAnalyzers(ImmutableArray.Create(analyzer));

        var diagnostics = await compilationWithAnalyzers.GetAnalyzerDiagnosticsAsync();

        diagnostics
            .Where(d => d.Id == "AFAN0302")
            .Should()
            .BeEmpty(
                "AFAN0302 must NOT be reported when mapper.Map is called on an in-memory IEnumerable collection."
            );
    }
}
