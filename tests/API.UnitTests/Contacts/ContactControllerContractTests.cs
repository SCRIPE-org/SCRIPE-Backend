using System.Reflection;
using API.Controllers;
using Core.Application.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.UnitTests.Contacts;

public sealed class PartyControllerContractTests
{
    [Fact]
    public void CreatePerson_UsesTypedRouteAndRequiresBothCreationPermissions()
    {
        var action = typeof(ContactsController).GetMethod(nameof(ContactsController.CreatePerson))!;

        Assert.Equal("people", action.GetCustomAttribute<HttpPostAttribute>()?.Template);
        Assert.Contains(action.GetCustomAttributes<PermissionRequiredAttribute>(), x =>
            x.Permission == "contacts.create"
        );
        Assert.Contains(action.GetCustomAttributes<PermissionRequiredAttribute>(), x =>
            x.Permission == "person-profiles.create"
        );
        Assert.DoesNotContain(action.GetParameters(), parameter =>
            parameter.GetCustomAttribute<FromHeaderAttribute>() is not null
        );
    }

    [Fact]
    public void LegacyRootCreate_RouteRemainsAvailableForConsumerCutover()
    {
        var action = typeof(ContactsController).GetMethod(nameof(ContactsController.Create))!;

        Assert.Null(action.GetCustomAttribute<HttpPostAttribute>()?.Template);
        Assert.Contains(action.GetCustomAttributes<PermissionRequiredAttribute>(), x =>
            x.Permission == "contacts.create"
        );
    }
}
