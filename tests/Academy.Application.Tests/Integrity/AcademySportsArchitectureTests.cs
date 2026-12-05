using System;
using System.Linq;
using System.Reflection;
using Academy.Application.Commands;
using Academy.Application.Queries;
using AstraFlow.Assertions;
using Core.Application.Abstractions.Sports;
using Xunit;

namespace Academy.Application.Tests.Integrity;

/// <summary>
/// Architectural integrity tests ensuring the complete decoupling of Academy.Application
/// from SportsCore.Application, enforcing SCRIPE Clean Architecture rule BE-021.
/// </summary>
public sealed class AcademySportsArchitectureTests
{
    private static readonly Assembly AcademyApplicationAssembly =
        typeof(RegisterChildAthleteCommandHandler).Assembly;
    private static readonly Assembly AcademyInfrastructureAssembly =
        typeof(Academy.Infrastructure.DependencyInjection).Assembly;

    [Fact]
    public void AcademyApplication_MustNotReference_SportsCoreApplication()
    {
        var referencedAssemblies = AcademyApplicationAssembly
            .GetReferencedAssemblies()
            .Select(a => a.Name)
            .ToList();

        referencedAssemblies
            .Should()
            .NotContain(
                "SportsCore.Application",
                "Academy.Application must not directly reference SportsCore.Application (FINDING-ARCH-01 resolution)."
            );

        referencedAssemblies
            .Should()
            .NotContain(
                "SportsCore.Infrastructure",
                "Academy.Application must not directly reference SportsCore.Infrastructure."
            );
    }

    [Fact]
    public void AcademyApplication_Types_MustNotReference_SportsCoreTypes()
    {
        var allTypes = AcademyApplicationAssembly.GetTypes();

        foreach (var type in allTypes)
        {
            // Check field types
            foreach (
                var field in type.GetFields(
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
                )
            )
            {
                var fieldType = field.FieldType.FullName ?? "";
                fieldType
                    .StartsWith("SportsCore.", StringComparison.Ordinal)
                    .Should()
                    .BeFalse(
                        $"Type '{type.FullName}' contains field '{field.Name}' of SportsCore type '{fieldType}'."
                    );
            }

            // Check property types
            foreach (
                var prop in type.GetProperties(
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
                )
            )
            {
                var propType = prop.PropertyType.FullName ?? "";
                propType
                    .StartsWith("SportsCore.", StringComparison.Ordinal)
                    .Should()
                    .BeFalse(
                        $"Type '{type.FullName}' contains property '{prop.Name}' of SportsCore type '{propType}'."
                    );
            }

            // Check constructor parameters
            foreach (
                var ctor in type.GetConstructors(
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
                )
            )
            {
                foreach (var param in ctor.GetParameters())
                {
                    var paramType = param.ParameterType.FullName ?? "";
                    paramType
                        .StartsWith("SportsCore.", StringComparison.Ordinal)
                        .Should()
                        .BeFalse(
                            $"Constructor in '{type.FullName}' accepts parameter '{param.Name}' of SportsCore type '{paramType}'."
                        );
                }
            }
        }
    }

    [Fact]
    public void AcademySportsContract_IsDeclaredIn_AcademyApplicationContracts()
    {
        typeof(ISportsCoreContract).Namespace.Should().Be("Core.Application.Abstractions.Sports");
        typeof(SportDto).Namespace.Should().Be("Core.Application.Abstractions.Sports");
        typeof(DisciplineDto).Namespace.Should().Be("Core.Application.Abstractions.Sports");
        typeof(AthleteProfileDto).Namespace.Should().Be("Core.Application.Abstractions.Sports");
        typeof(AthleteSportParticipationDto)
            .Namespace.Should()
            .Be("Core.Application.Abstractions.Sports");
        typeof(CoachSportProfileDto).Namespace.Should().Be("Core.Application.Abstractions.Sports");
    }

    [Fact]
    public void AcademyApplication_Handlers_DependOn_ISportsCoreContract()
    {
        // Assert command handlers use Core ISportsCoreContract
        AssertConstructorParameterType<RegisterChildAthleteCommandHandler>(
            typeof(ISportsCoreContract)
        );
        AssertConstructorParameterType<RegisterAdultAthleteCommandHandler>(
            typeof(ISportsCoreContract)
        );
        AssertConstructorParameterType<AddAthleteSportParticipationCommandHandler>(
            typeof(ISportsCoreContract)
        );
        AssertConstructorParameterType<AssignGroupCoachCommandHandler>(typeof(ISportsCoreContract));
        AssertConstructorParameterType<CreateProgramCommandHandler>(typeof(ISportsCoreContract));
        AssertConstructorParameterType<EnableAcademySportCommandHandler>(
            typeof(ISportsCoreContract)
        );
        AssertConstructorParameterType<Academy.Application.Services.TrainingSessionService>(
            typeof(ISportsCoreContract)
        );

        // Assert query handlers use Core ISportsCoreContract
        AssertConstructorParameterType<GetAthletesQueryHandler>(typeof(ISportsCoreContract));
        AssertConstructorParameterType<GetAcademyTenantSportsQueryHandler>(
            typeof(ISportsCoreContract)
        );
        AssertConstructorParameterType<GetAcademySetupSportsQueryHandler>(
            typeof(ISportsCoreContract)
        );
        AssertConstructorParameterType<GetAvailableCoachesQueryHandler>(
            typeof(ISportsCoreContract)
        );
    }

    [Fact]
    public void AcademyAssemblies_DoNotRetainRetiredBridgeContractsOrAdapters()
    {
        var academyAssemblies = new[]
        {
            AcademyApplicationAssembly,
            typeof(Academy.Infrastructure.DependencyInjection).Assembly,
        };

        var retiredNames = new HashSet<string>(StringComparer.Ordinal)
        {
            "IAcademySportsContract",
            "AcademySportsAdapter",
            "IAcademyCodexSessionContract",
            "IAcademyCodexAttendanceContract",
            "AcademyCodexIntegrationAdapters",
            "MultiBranchScopeEvaluator",
        };

        var residualTypes = academyAssemblies
            .SelectMany(a => a.GetTypes())
            .Where(t => retiredNames.Contains(t.Name))
            .Select(t => t.FullName)
            .ToList();

        residualTypes
            .Should()
            .BeEmpty(
                "All legacy bridge shims must remain permanently retired after Lock C3 convergence."
            );
    }

    private static void AssertConstructorParameterType<TConsumer>(Type expectedContractType)
    {
        var ctors = typeof(TConsumer).GetConstructors();
        var parameterTypes = ctors
            .SelectMany(c => c.GetParameters())
            .Select(p => p.ParameterType)
            .ToList();

        parameterTypes
            .Should()
            .Contain(
                expectedContractType,
                $"{typeof(TConsumer).Name} must inject {expectedContractType.Name} instead of direct external references."
            );
    }
}
