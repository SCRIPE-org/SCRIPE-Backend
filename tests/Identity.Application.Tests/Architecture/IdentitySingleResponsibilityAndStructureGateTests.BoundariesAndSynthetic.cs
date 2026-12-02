using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AstraFlow.Assertions;
using Xunit;

namespace Identity.Application.Tests.Architecture;

/// <summary>
/// Layer dependency, CQRS Result compliance, controller sealing, and synthetic violation gate tests for <see cref="IdentitySingleResponsibilityAndStructureGateTests"/>.
/// </summary>
public sealed partial class IdentitySingleResponsibilityAndStructureGateTests
{
    /// <summary>
    /// Verifies that <c>Identity.Domain</c> has zero dependencies on Application, Infrastructure, EF Core, Mediator, or query-filter bypasses.
    /// </summary>
    [Fact]
    public void DomainLayer_HasZeroApplicationInfrastructureOrEfDependencies()
    {
        var prohibited = new[]
        {
            "using Identity.Application",
            "using Identity.Infrastructure",
            "using Microsoft.EntityFrameworkCore",
            "using AstraFlow.Mediator",
            "using Microsoft.AspNetCore",
            ".IgnoreQueryFilters(",
        };

        var violations = FindProhibitedTokens(DomainRoot, prohibited);
        violations
            .Should()
            .BeEmpty("Identity.Domain must remain persistence- and transport-agnostic");
    }

    /// <summary>
    /// Verifies that <c>Identity.Application</c> has zero EF Core or Infrastructure references (<c>BE-021</c>).
    /// </summary>
    [Fact]
    public void ApplicationLayer_HasZeroInfrastructureOrEfCoreDependencies()
    {
        var prohibited = new[]
        {
            "using Identity.Infrastructure",
            "using Microsoft.EntityFrameworkCore",
            "Microsoft.EntityFrameworkCore.",
            ".IgnoreQueryFilters(",
            ".AsNoTracking(",
            ".AsSplitQuery(",
            "EF.Functions",
        };

        var violations = FindProhibitedTokens(ApplicationRoot, prohibited);
        violations
            .Should()
            .BeEmpty(
                "BE-021 requires Identity.Application to decouple from EF Core and Infrastructure"
            );
    }

    /// <summary>
    /// Verifies that CQRS Command and Query handlers follow the <c>Result</c>/<c>Result&lt;T&gt;</c> contract and never throw business exceptions.
    /// </summary>
    [Fact]
    public void CqrsHandlers_FollowResultConventions_AndNeverThrowBusinessExceptions()
    {
        var violations = new List<string>();
        foreach (var file in IdentityStructureGateScanner.EnumerateSourceFiles(ApplicationRoot))
        {
            var fileName = Path.GetFileName(file);
            if (
                !fileName.EndsWith("CommandHandler.cs", StringComparison.Ordinal)
                && !fileName.EndsWith("QueryHandler.cs", StringComparison.Ordinal)
            )
            {
                continue;
            }

            var error = IdentityStructureGateScanner.CheckHandlerCompliance(
                File.ReadAllText(file),
                fileName,
                AllowedRawPublicQueryHandlers
            );
            if (error is not null)
            {
                violations.Add($"{NormalizeRel(ApplicationRoot, file)}: {error}");
            }
        }

        violations
            .Should()
            .BeEmpty(
                "Identity CQRS handlers must return Result/Result<T> and avoid throwing expected business exceptions"
            );
    }

    /// <summary>
    /// Verifies that Identity cross-module readers and resolvers remain side-effect free and Identity API controllers are <c>sealed</c>.
    /// </summary>
    [Fact]
    public void ReadOnlyInfrastructureComponents_AreSideEffectFree_AndIdentityControllersAreSealed()
    {
        var prohibitedFolder = Path.Combine(InfrastructureRoot, "Cross" + "Module");
        Directory
            .Exists(prohibitedFolder)
            .Should()
            .BeFalse(
                "Prohibited CrossModule folders must not exist; place contract implementations in Services/"
            );

        var writeViolations = new List<string>();
        var servicesDir = Path.Combine(InfrastructureRoot, "Services");
        foreach (var file in IdentityStructureGateScanner.EnumerateSourceFiles(servicesDir))
        {
            var name = Path.GetFileNameWithoutExtension(file);
            if (
                !name.EndsWith("Reader", StringComparison.Ordinal)
                && !name.EndsWith("Resolver", StringComparison.Ordinal)
            )
            {
                continue;
            }

            var code = IdentityStructureGateScanner.StripCommentsAndLiterals(
                File.ReadAllText(file)
            );
            if (code.Contains("SaveChangesAsync", StringComparison.Ordinal))
            {
                writeViolations.Add(NormalizeRel(InfrastructureRoot, file));
            }
        }

        var unsealedControllers = EnumerateIdentityControllers()
            .Where(file =>
                IdentityStructureGateScanner.HasUnsealedControllerClass(File.ReadAllText(file))
            )
            .Select(file => NormalizeRel(BackendRoot, file))
            .ToList();

        writeViolations
            .Should()
            .BeEmpty("Reader and Resolver infrastructure services must be read-only");
        unsealedControllers
            .Should()
            .BeEmpty("Host API controllers belonging to Identity must be sealed");
    }

    /// <summary>
    /// Verifies that synthetic <c>BE-001</c>, <c>Result&lt;T&gt;</c>, exception-throw, and controller-sealing violations are accurately detected.
    /// </summary>
    [Fact]
    public void SyntheticViolations_AreCaughtByGateScanner()
    {
        var multiTypeSample = string.Join(
            Environment.NewLine,
            "namespace Identity.Sample;",
            "public sealed class FirstType { }",
            "public sealed record SecondType(string Value);"
        );

        var throwingHandlerSample = string.Join(
            Environment.NewLine,
            "using AstraFlow.Contracts;",
            "namespace Identity.Application.Commands.Sample;",
            "public sealed class CreateSampleCommandHandler : IRequestHandler<CreateSampleCommand, Result<Guid>>",
            "{",
            "    public Task<Result<Guid>> Handle(CreateSampleCommand req, CancellationToken ct) =>",
            "        throw new InvalidOperationException(\"business error\");",
            "}"
        );

        var nonResultHandlerSample = string.Join(
            Environment.NewLine,
            "namespace Identity.Application.Commands.Sample;",
            "public sealed class BadSampleCommandHandler : IRequestHandler<BadSampleCommand, string> { }"
        );

        var unsealedControllerSample = string.Join(
            Environment.NewLine,
            "namespace API.Controllers;",
            "public partial class UnsealedSampleController : ControllerBase { }"
        );

        IdentityStructureGateScanner.GetTopLevelTypeNames(multiTypeSample).Should().HaveCount(2);
        IdentityStructureGateScanner
            .CheckHandlerCompliance(
                throwingHandlerSample,
                "CreateSampleCommandHandler.cs",
                AllowedRawPublicQueryHandlers
            )
            .Should()
            .NotBeNull();
        IdentityStructureGateScanner
            .CheckHandlerCompliance(
                nonResultHandlerSample,
                "BadSampleCommandHandler.cs",
                AllowedRawPublicQueryHandlers
            )
            .Should()
            .NotBeNull();
        IdentityStructureGateScanner
            .HasUnsealedControllerClass(unsealedControllerSample)
            .Should()
            .BeTrue();
    }

    private static List<string> FindProhibitedTokens(string root, string[] prohibited)
    {
        var violations = new List<string>();
        foreach (var file in IdentityStructureGateScanner.EnumerateSourceFiles(root))
        {
            var code = IdentityStructureGateScanner.StripCommentsAndLiterals(
                File.ReadAllText(file)
            );
            foreach (var token in prohibited)
            {
                if (code.Contains(token, StringComparison.Ordinal))
                {
                    violations.Add($"{NormalizeRel(root, file)} contains '{token}'");
                }
            }
        }

        return violations;
    }
}
