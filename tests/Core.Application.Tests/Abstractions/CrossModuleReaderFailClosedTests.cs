using System.Linq;
using System.Reflection;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Xunit;

namespace Core.Application.Tests.Abstractions;

/// <summary>
/// Regression guard for D-25: the three cross-module validation readers
/// (<see cref="ISiteReader"/>, <see cref="IContactReader"/>, <see cref="IStaffReader"/>)
/// must have exactly one real, repository-backed implementation and no permissive
/// no-op fallback.
///
/// Scans only the two assemblies where such an implementation could plausibly live —
/// the interface's own home (<c>Core.Application</c>) and the owning module's
/// Infrastructure assembly — rather than the whole ambient <c>AppDomain</c>. A
/// solution-wide test run can load multiple test projects' own private copies of
/// shared assemblies into one host process; scanning everything loaded makes the
/// result depend on execution order and hosting strategy instead of on the code.
/// </summary>
public sealed class CrossModuleReaderFailClosedTests
{
    [Fact]
    public void ISiteReader_HasExactlyOneImplementationAndItIsNotANoOp()
    {
        AssertExactlyOneRealImplementation<ISiteReader>(
            typeof(OrganizationCore.Infrastructure.Services.SiteReader)
        );
    }

    [Fact]
    public void IBranchReader_HasExactlyOneImplementationAndItIsNotANoOp()
    {
        AssertExactlyOneRealImplementation<IBranchReader>(
            typeof(OrganizationCore.Infrastructure.Services.BranchReader)
        );
    }

    [Fact]
    public void IDepartmentReader_HasExactlyOneImplementationAndItIsNotANoOp()
    {
        AssertExactlyOneRealImplementation<IDepartmentReader>(
            typeof(OrganizationCore.Infrastructure.Services.DepartmentReader)
        );
    }

    [Fact]
    public void IContactReader_HasExactlyOneImplementationAndItIsNotANoOp()
    {
        AssertExactlyOneRealImplementation<IContactReader>(
            typeof(Contacts.Infrastructure.Services.ContactReader)
        );
    }

    [Fact]
    public void IStaffReader_HasExactlyOneImplementationAndItIsNotANoOp()
    {
        AssertExactlyOneRealImplementation<IStaffReader>(
            typeof(Hrms.Infrastructure.Services.StaffReader)
        );
    }

    [Fact]
    public void IFacilityResourceProfileReader_HasExactlyOneImplementationAndItIsNotANoOp()
    {
        AssertExactlyOneRealImplementation<IFacilityResourceProfileReader>(
            typeof(Venue.Infrastructure.Services.FacilityResourceProfileReader)
        );
    }

    [Fact]
    public void IAnalyticsRecorder_MayHaveAnApprovedNoOpAlongsideTheRealImplementation()
    {
        var candidates = TypesImplementing<IAnalyticsRecorder>(
            typeof(IAnalyticsRecorder).Assembly,
            typeof(Analytics.Infrastructure.Recording.AnalyticsRecorder).Assembly
        );

        candidates.Should().Contain(t => t == typeof(NoOpAnalyticsRecorder));
        candidates
            .Should()
            .Contain(t => t == typeof(Analytics.Infrastructure.Recording.AnalyticsRecorder));
        candidates.Should().HaveCount(2);
    }

    private static void AssertExactlyOneRealImplementation<TReader>(Type knownRealImplementation)
    {
        var candidates = TypesImplementing<TReader>(
            typeof(TReader).Assembly,
            knownRealImplementation.Assembly
        );

        candidates
            .Should()
            .HaveCount(
                1,
                $"{typeof(TReader).Name} must have exactly one real, repository-backed implementation "
                    + "in its owning module — never zero (silently unreachable) and never more than one "
                    + "(an ambiguous or shadow no-op default)"
            );

        candidates[0].Should().Be(knownRealImplementation);
        candidates[0]
            .Name.Should()
            .NotContain(
                "NoOp",
                $"{typeof(TReader).Name} is a validation reader (D-25) — it must never silently succeed "
                    + "when unavailable, unlike IAnalyticsRecorder's approved telemetry-degradation fallback"
            );
    }

    private static List<Type> TypesImplementing<TInterface>(params Assembly[] assemblies)
    {
        return assemblies
            .SelectMany(GetLoadableTypes)
            .Where(t => t.IsClass && !t.IsAbstract && typeof(TInterface).IsAssignableFrom(t))
            .Distinct()
            .ToList();
    }

    /// <summary>
    /// Tolerates an assembly that partially fails to reflect (e.g. a referenced
    /// dependency not resolvable in the test host) by keeping whatever types DID load
    /// instead of discarding the whole assembly.
    /// </summary>
    private static IEnumerable<Type> GetLoadableTypes(Assembly assembly)
    {
        Type?[] types;
        try
        {
            types = assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            types = ex.Types;
        }

        return types.Where(t => t is not null)!;
    }
}
