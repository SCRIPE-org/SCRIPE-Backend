using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AstraFlow.Assertions;
using Xunit;
using Xunit.Abstractions;

namespace Identity.Application.Tests.Architecture;

/// <summary>
/// Structural and architectural fitness gates for the Identity module (<c>BE-001</c>, <c>BE-020</c>, <c>BE-021</c>,
/// <c>Result&lt;T&gt;</c> handler contracts, Clean Architecture boundaries, and synthetic violation detection).
/// </summary>
public sealed partial class IdentitySingleResponsibilityAndStructureGateTests
{
    private const int MaxSourceLinesPerFile = 300;
    private const string FileExceptionMarker = "FILE-" + "EXCEPTION";

    private static readonly string BackendRoot = IdentityStructureGateScanner.LocateBackendRoot();
    private static readonly string DomainRoot = Path.Combine(
        BackendRoot,
        "src",
        "Modules",
        "Identity",
        "Identity.Domain"
    );
    private static readonly string ApplicationRoot = Path.Combine(
        BackendRoot,
        "src",
        "Modules",
        "Identity",
        "Identity.Application"
    );
    private static readonly string InfrastructureRoot = Path.Combine(
        BackendRoot,
        "src",
        "Modules",
        "Identity",
        "Identity.Infrastructure"
    );
    private static readonly string ControllersRoot = Path.Combine(
        BackendRoot,
        "src",
        "Host",
        "API",
        "Controllers"
    );

    private static readonly HashSet<string> AllowedRawPublicQueryHandlers = new(
        StringComparer.Ordinal
    )
    {
        "GetPlatformHealthQueryHandler",
        "CheckSubdomainAvailabilityQueryHandler",
        "GetPricingContextQueryHandler",
        "GetPublicCategoriesQueryHandler",
        "GetPublicEditionsQueryHandler",
        "GetSignupStatusQueryHandler",
        "ResumeSignupSessionQueryHandler",
    };

    private readonly ITestOutputHelper _output;

    /// <summary>
    /// Initializes a new instance of the <see cref="IdentitySingleResponsibilityAndStructureGateTests"/> class.
    /// </summary>
    /// <param name="output">xUnit diagnostic output writer.</param>
    public IdentitySingleResponsibilityAndStructureGateTests(ITestOutputHelper output)
    {
        _output = output;
    }

    /// <summary>
    /// Verifies that every file in <c>Identity.Domain</c> and <c>Identity.Infrastructure</c> declares at most one top-level type (<c>BE-001</c>).
    /// </summary>
    [Fact]
    public void DomainAndInfrastructure_Files_ContainAtMostOneTopLevelType()
    {
        var violations = new List<string>();
        foreach (var root in new[] { DomainRoot, InfrastructureRoot })
        {
            foreach (
                var file in IdentityStructureGateScanner.EnumerateSourceFiles(
                    root,
                    excludeMigrations: true
                )
            )
            {
                var types = IdentityStructureGateScanner.GetTopLevelTypeNames(
                    File.ReadAllText(file)
                );
                if (types.Count > 1)
                {
                    violations.Add(
                        $"{NormalizeRel(BackendRoot, file)} -> {types.Count} types ({string.Join(", ", types)})"
                    );
                }
            }
        }

        violations
            .Should()
            .BeEmpty(
                "BE-001 requires at most one top-level type per file across Identity.Domain and Identity.Infrastructure"
            );
    }

    /// <summary>
    /// Verifies that <c>Identity.Application</c> files declare at most one top-level type (<c>BE-001</c>).
    /// </summary>
    [Fact]
    public void Application_Files_ContainAtMostOneTopLevelType()
    {
        var violations = new List<string>();

        foreach (var file in IdentityStructureGateScanner.EnumerateSourceFiles(ApplicationRoot))
        {
            var rel = NormalizeRel(ApplicationRoot, file);
            var types = IdentityStructureGateScanner.GetTopLevelTypeNames(File.ReadAllText(file));
            if (types.Count > 1)
            {
                violations.Add($"{rel} -> {types.Count} types ({string.Join(", ", types)})");
            }
        }

        _output.WriteLine($"Verified single-type isolation across {ApplicationRoot}.");
        violations
            .Should()
            .BeEmpty(
                "BE-001 requires at most one top-level type per file in Identity.Application. Violations: {0}",
                string.Join("; ", violations)
            );
    }

    /// <summary>
    /// Enforces the 300-line file cap (<c>BE-020</c>) and bans line-limit suppression bypasses across all Identity projects and controllers.
    /// </summary>
    [Fact]
    public void IdentityModuleFiles_RespectMax300Lines_AndContainNoFileExceptions()
    {
        var lineViolations = new List<string>();
        var exceptionViolations = new List<string>();

        var files = IdentityStructureGateScanner
            .EnumerateSourceFiles(DomainRoot)
            .Concat(IdentityStructureGateScanner.EnumerateSourceFiles(ApplicationRoot))
            .Concat(
                IdentityStructureGateScanner.EnumerateSourceFiles(
                    InfrastructureRoot,
                    excludeMigrations: true
                )
            )
            .Concat(EnumerateIdentityControllers());

        foreach (var file in files)
        {
            var lines = File.ReadAllLines(file);
            var rel = NormalizeRel(BackendRoot, file);
            if (lines.Length > MaxSourceLinesPerFile)
            {
                lineViolations.Add($"{rel} ({lines.Length}L)");
            }

            if (File.ReadAllText(file).Contains(FileExceptionMarker, StringComparison.Ordinal))
            {
                exceptionViolations.Add(rel);
            }
        }

        exceptionViolations.Should().BeEmpty("BE-020 prohibits line-limit suppression markers");
        lineViolations
            .Should()
            .BeEmpty(
                $"BE-020 requires every Identity source file to stay <= {MaxSourceLinesPerFile} lines. Violations: {{0}}",
                string.Join("; ", lineViolations)
            );
    }

    private static IEnumerable<string> EnumerateIdentityControllers()
    {
        foreach (var file in IdentityStructureGateScanner.EnumerateSourceFiles(ControllersRoot))
        {
            var rel = NormalizeRel(ControllersRoot, file);
            if (
                rel.StartsWith("Identity/", StringComparison.OrdinalIgnoreCase)
                || rel.StartsWith("Auth/", StringComparison.OrdinalIgnoreCase)
                || File.ReadAllText(file)
                    .Contains("BelongsToModule(\"Identity\")", StringComparison.Ordinal)
            )
            {
                yield return file;
            }
        }
    }

    private static string NormalizeRel(string root, string fullPath) =>
        Path.GetRelativePath(root, fullPath).Replace('\\', '/');
}
