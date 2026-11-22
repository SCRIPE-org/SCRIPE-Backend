using System.Reflection;
using API.Controllers;
using Core.Application.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.UnitTests.PartyKernel;

public sealed class PartyControllerContractTests
{
    [Fact]
    public void CreatePerson_UsesTypedRouteAndRequiresBothCreationPermissions()
    {
        var action = typeof(PartiesController).GetMethod(nameof(PartiesController.CreatePerson))!;

        Assert.Equal("people", action.GetCustomAttribute<HttpPostAttribute>()?.Template);
        Assert.Contains(
            action.GetCustomAttributes<PermissionRequiredAttribute>(),
            x => x.Permission == "parties.create"
        );
        Assert.Contains(
            action.GetCustomAttributes<PermissionRequiredAttribute>(),
            x => x.Permission == "party-people.create"
        );
        Assert.DoesNotContain(
            action.GetParameters(),
            parameter => parameter.GetCustomAttribute<FromHeaderAttribute>() is not null
        );
    }

    [Fact]
    public void LegacyRootCreate_RouteRemainsAvailableForConsumerCutover()
    {
        var action = typeof(PartiesController).GetMethod(nameof(PartiesController.Create))!;

        Assert.Null(action.GetCustomAttribute<HttpPostAttribute>()?.Template);
        Assert.Contains(
            action.GetCustomAttributes<PermissionRequiredAttribute>(),
            x => x.Permission == "parties.create"
        );
    }
}
