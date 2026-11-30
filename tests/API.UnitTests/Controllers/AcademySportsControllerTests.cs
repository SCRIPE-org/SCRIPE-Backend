using System.Reflection;
using API.Controllers;
using AstraFlow.Assertions;
using Core.Application.Authorization;

namespace API.UnitTests.Controllers;

public sealed class AcademySportsControllerTests
{
    [Theory]
    [InlineData(nameof(AcademySportsController.GetSetupSports), "academy-programs.view")]
    [InlineData(nameof(AcademySportsController.GetTenantSports), "academy-programs.view")]
    [InlineData(nameof(AcademySportsController.EnableSport), "academy-programs.update")]
    [InlineData(nameof(AcademySportsController.DisableSport), "academy-programs.update")]
    public void Actions_require_the_expected_academy_permission(
        string actionName,
        string permission
    )
    {
        var action = typeof(AcademySportsController).GetMethod(actionName);

        action.Should().NotBeNull();
        var attribute = action!.GetCustomAttribute<PermissionRequiredAttribute>();

        attribute.Should().NotBeNull();
        attribute!.Permission.Should().Be(permission);
    }
}
