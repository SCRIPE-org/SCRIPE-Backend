using System.Reflection;
using API.Controllers;
using Core.Application.Authorization;

namespace API.UnitTests.Controllers;

public sealed class AuditControllerAuthorizationTests
{
    [Fact]
    public void HubSummary_RequiresAuditViewPermission()
    {
        var action = typeof(AuditController).GetMethod(nameof(AuditController.GetHubSummary))!;

        Assert.Contains(
            action.GetCustomAttributes<PermissionRequiredAttribute>(),
            requirement => requirement.Permission == "audit.view"
        );
    }
}
