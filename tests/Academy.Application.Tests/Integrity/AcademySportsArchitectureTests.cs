using System;
using System.Linq;
using System.Reflection;
using AstraFlow.Assertions;
using Academy.Application.Commands;
using Academy.Application.Contracts;
using Academy.Application.Queries;
using Academy.Infrastructure.Adapters;
using Xunit;

namespace Academy.Application.Tests.Integrity;

/// <summary>
/// Architectural integrity tests ensuring the complete decoupling of Academy.Application
/// from SportsCore.Application, enforcing SCRIPE Clean Architecture rule BE-021.
/// </summary>
public sealed class AcademySportsArchitectureTests
{
    private static readonly Assembly AcademyApplicationAssembly = typeof(IAcademySportsContract).Assembly;
    private static readonly Assembly AcademyInfrastructureAssembly = typeof(AcademySportsAdapter).Assembly;

    [Fact]
    public void AcademyApplication_MustNotReference_SportsCoreApplication()
    {
        var referencedAssemblies = AcademyApplicationAssembly
            .GetReferencedAssemblies()
            .Select(a => a.Name)
            .ToList();

        referencedAssemblies.Should().NotContain("SportsCore.Application",
            "Academy.Application must not directly reference SportsCore.Application (FINDING-ARCH-01 resolution).");

        referencedAssemblies.Should().NotContain("SportsCore.Infrastructure",
            "Academy.Application must not directly reference SportsCore.Infrastructure.");
    }

    [Fact]
    public void AcademyApplication_Types_MustNotReference_SportsCoreTypes()
    {
        var allTypes = AcademyApplicationAssembly.GetTypes();

        foreach (var type in allTypes)
        {
            // Check field types
            foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
            {
                var fieldType = field.FieldType.FullName ?? "";
                fieldType.StartsWith("SportsCore.", StringComparison.Ordinal).Should().BeFalse(
                    $"Type '{type.FullName}' contains field '{field.Name}' of SportsCore type '{fieldType}'.");
            }

            // Check property types
            foreach (var prop in type.GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
            {
                var propType = prop.PropertyType.FullName ?? "";
                propType.StartsWith("SportsCore.", StringComparison.Ordinal).Should().BeFalse(
                    $"Type '{type.FullName}' contains property '{prop.Name}' of SportsCore type '{propType}'.");
            }

            // Check constructor parameters
            foreach (var ctor in type.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
            {
                foreach (var param in ctor.GetParameters())
                {
                    var paramType = param.ParameterType.FullName ?? "";
                    paramType.StartsWith("SportsCore.", StringComparison.Ordinal).Should().BeFalse(
                        $"Constructor in '{type.FullName}' accepts parameter '{param.Name}' of SportsCore type '{paramType}'.");
                }
            }
        }
    }

    [Fact]
    public void AcademySportsContract_IsDeclaredIn_AcademyApplicationContracts()
    {
        typeof(IAcademySportsContract).Namespace.Should().Be("Academy.Application.Contracts");
        typeof(SportDto).Namespace.Should().Be("Academy.Application.Contracts");
        typeof(DisciplineDto).Namespace.Should().Be("Academy.Application.Contracts");
        typeof(AthleteProfileDto).Namespace.Should().Be("Academy.Application.Contracts");
        typeof(AthleteSportParticipationDto).Namespace.Should().Be("Academy.Application.Contracts");
        typeof(CoachSportProfileDto).Namespace.Should().Be("Academy.Application.Contracts");
    }

    [Fact]
    public void AcademyApplication_Handlers_DependOn_IAcademySportsContract()
    {
        // Assert command handlers use IAcademySportsContract
        AssertConstructorParameterType<RegisterChildAthleteCommandHandler>(typeof(IAcademySportsContract));
        AssertConstructorParameterType<RegisterAdultAthleteCommandHandler>(typeof(IAcademySportsContract));
        AssertConstructorParameterType<AddAthleteSportParticipationCommandHandler>(typeof(IAcademySportsContract));
        AssertConstructorParameterType<AssignGroupCoachCommandHandler>(typeof(IAcademySportsContract));
        AssertConstructorParameterType<CreateProgramCommandHandler>(typeof(IAcademySportsContract));
        AssertConstructorParameterType<EnableAcademySportCommandHandler>(typeof(IAcademySportsContract));
        AssertConstructorParameterType<Academy.Application.Services.TrainingSessionService>(typeof(IAcademySportsContract));

        // Assert query handlers use IAcademySportsContract
        AssertConstructorParameterType<GetAthletesQueryHandler>(typeof(IAcademySportsContract));
        AssertConstructorParameterType<GetAcademyTenantSportsQueryHandler>(typeof(IAcademySportsContract));
        AssertConstructorParameterType<GetAcademySetupSportsQueryHandler>(typeof(IAcademySportsContract));
    }

    [Fact]
    public void AcademySportsAdapter_Implements_IAcademySportsContract_InInfrastructure()
    {
        typeof(AcademySportsAdapter).Namespace.Should().Be("Academy.Infrastructure.Adapters");
        typeof(IAcademySportsContract).IsAssignableFrom(typeof(AcademySportsAdapter)).Should().BeTrue();
    }

    private static void AssertConstructorParameterType<TConsumer>(Type expectedContractType)
    {
        var ctors = typeof(TConsumer).GetConstructors();
        var parameterTypes = ctors.SelectMany(c => c.GetParameters()).Select(p => p.ParameterType).ToList();

        parameterTypes.Should().Contain(expectedContractType,
            $"{typeof(TConsumer).Name} must inject {expectedContractType.Name} instead of direct external references.");
    }
}
