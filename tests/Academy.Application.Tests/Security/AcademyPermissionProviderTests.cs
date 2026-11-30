using Academy.Infrastructure.Providers;
using AstraFlow.Assertions;

namespace Academy.Application.Tests.Security;

public class AcademyPermissionProviderTests
{
    private readonly AcademyPermissionProvider _provider = new();

    [Fact]
    public void ModuleName_IsAcademy()
    {
        _provider.ModuleName.Should().Be("Academy");
    }

    [Fact]
    public void GetPermissions_ReturnsNonEmptyList()
    {
        var permissions = _provider.GetPermissions();
        permissions.Should().NotBeEmpty();
        permissions.Count.Should().BeGreaterThanOrEqualTo(30);
    }

    [Fact]
    public void GetPermissions_AllDeclareRequiredModuleAndFeature()
    {
        var permissions = _provider.GetPermissions();
        foreach (var perm in permissions)
        {
            perm.RequiredModule.Should()
                .Be(
                    "Academy",
                    $"Permission {perm.Resource}.{perm.Action} must declare RequiredModule = Academy"
                );
            perm.RequiredFeature.Should()
                .Be(
                    "Academy.Enabled",
                    $"Permission {perm.Resource}.{perm.Action} must declare RequiredFeature = Academy.Enabled"
                );
            perm.Resource.Should().NotBeNullOrWhiteSpace();
            perm.Action.Should().NotBeNullOrWhiteSpace();
            perm.NameEn.Should().NotBeNullOrWhiteSpace();
            perm.NameAr.Should().NotBeNullOrWhiteSpace();
        }
    }

    [Fact]
    public void GetPermissions_ContainsCoreOperationalResources()
    {
        var permissions = _provider.GetPermissions();
        var resources = permissions.Select(p => p.Resource).Distinct().ToList();

        resources.Should().Contain("academy-overview");
        resources.Should().Contain("academy-programs");
        resources.Should().Contain("academy-offerings");
        resources.Should().Contain("academy-trials");
        resources.Should().Contain("academy-enrollments");
        resources.Should().Contain("academy-groups");
        resources.Should().Contain("academy-sessions");
        resources.Should().Contain("academy-attendance");
        resources.Should().Contain("academy-locations");
        resources.Should().Contain("academy-assessments");
    }

    [Fact]
    public void GetPermissions_NoDuplicateKeys()
    {
        var permissions = _provider.GetPermissions();
        var keys = permissions.Select(p => $"{p.Resource}.{p.Action}").ToList();
        var distinctKeys = keys.Distinct().ToList();

        keys.Count.Should()
            .Be(
                distinctKeys.Count,
                "All permission resource+action keys must be globally unique within the module"
            );
    }
}
