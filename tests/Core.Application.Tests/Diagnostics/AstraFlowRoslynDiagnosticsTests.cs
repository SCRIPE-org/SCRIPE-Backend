using System.Collections.Immutable;
using System.Reflection;
using AstraFlow.Mapper;
using AstraFlow.Security;
using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Xunit;

namespace Core.Application.Tests.Diagnostics;

/// <summary>
/// Verifies compile-time Roslyn diagnostics in AstraFlow 2.3.0:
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

    private static readonly string GeneratorsDllPath = Path.Combine(
        NugetPackagesRoot,
        "astraflow.generators",
        "2.3.0",
        "analyzers",
        "dotnet",
        "cs",
        "AstraFlow.Generators.dll"
    );

    private static readonly string AnalyzersDllPath = Path.Combine(
        NugetPackagesRoot,
        "astraflow.analyzers",
        "2.3.0",
        "analyzers",
        "dotnet",
        "cs",
        "AstraFlow.Analyzers.dll"
    );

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

        driver.RunGeneratorsAndUpdateCompilation(compilation, out _, out var diagnostics);

        var afm001 = diagnostics.FirstOrDefault(d => d.Id == "AFM001");
        afm001
            .Should()
            .NotBeNull("Generator must report AFM001 when destination property is sensitive.");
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
        afm001.Should().NotBeNull("Generator must report AFM001 when destination is a record.");
        afm001!.Severity.Should().Be(DiagnosticSeverity.Error);
    }

    [Fact]
    public void AFM001_WhenDestinationHasInheritance_EmitsErrorDiagnostic()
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

        driver.RunGeneratorsAndUpdateCompilation(compilation, out _, out var diagnostics);

        var afm001 = diagnostics.FirstOrDefault(d => d.Id == "AFM001");
        afm001.Should().NotBeNull("Generator must report AFM001 when model has inheritance.");
        afm001!.Severity.Should().Be(DiagnosticSeverity.Error);
        afm001.GetMessage().Should().Contain("without inheritance");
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
        afan0302
            .Should()
            .NotBeNull(
                "AFAN0302 analyzer must report warning when mapper call is inside IQueryable expression tree."
            );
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
