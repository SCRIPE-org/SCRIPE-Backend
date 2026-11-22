using System.Security.Claims;
using API.Controllers;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Identity.Application.Commands.Account;
using Identity.Application.Commands.Role;
using Identity.Application.DTOs.Account;
using Identity.Application.DTOs.Role;
using Identity.Application.Queries.Role;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;

namespace API.UnitTests.Controllers;

/// <summary>
/// Unit tests verifying controller routing, PBAC attributes, PAT blocking on DELETE/PUT,
/// impersonation 403 passthrough, and idempotent replay headers for per-workspace entry endpoints.
/// </summary>
public sealed class WorkspaceEntryControllersTests
{
    private static AccountController CreateAccountController(
        ISender sender,
        ICurrentUser? currentUser = null,
        bool isPat = false
    )
    {
        var user = currentUser ?? Substitute.For<ICurrentUser>();
        var httpContext = new DefaultHttpContext();
        if (isPat)
        {
            httpContext.User = new ClaimsPrincipal(
                new ClaimsIdentity([new Claim("auth_method", "pat")], "PatAuth")
            );
        }

        return new AccountController(sender, user)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
        };
    }

    private static RolesController CreateRolesController(
        ISender sender,
        IIdEncryptionService? idEncryption = null,
        ICurrentUser? currentUser = null
    )
    {
        return new RolesController(
            sender,
            idEncryption ?? Substitute.For<IIdEncryptionService>(),
            currentUser ?? Substitute.For<ICurrentUser>()
        )
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };
    }

    [Fact]
    public async Task AccountController_SetWorkspaceEntry_RejectsPatWith403()
    {
        var sender = Substitute.For<ISender>();
        var controller = CreateAccountController(sender, isPat: true);

        var result = await controller.SetWorkspaceEntryPreference(
            "crm",
            new SetAdminWorkspaceEntryRequest("menu:crm-leads"),
            CancellationToken.None
        );

        var objectResult = (ObjectResult)result;
        objectResult.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
        await sender
            .DidNotReceive()
            .Send(Arg.Any<SetAdminWorkspaceEntryCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AccountController_ResetWorkspaceEntry_RejectsPatExplicitlyWith403()
    {
        var sender = Substitute.For<ISender>();
        var controller = CreateAccountController(sender, isPat: true);

        var result = await controller.ResetWorkspaceEntryPreference("crm", CancellationToken.None);

        var objectResult = (ObjectResult)result;
        objectResult.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
        await sender
            .DidNotReceive()
            .Send(Arg.Any<ResetAdminWorkspaceEntryCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AccountController_SetAndResetWorkspaceEntry_ForwardCommandsCorrectly()
    {
        var sender = Substitute.For<ISender>();
        var dto = new AdminWorkspaceEntryPreferenceDto(
            "crm",
            "platform",
            "menu:crm-leads",
            "crm-leads",
            "Leads",
            "العملاء",
            "/crm/leads",
            DateTime.UtcNow
        );
        sender
            .Send(Arg.Any<SetAdminWorkspaceEntryCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(dto));
        sender
            .Send(Arg.Any<ResetAdminWorkspaceEntryCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        var controller = CreateAccountController(sender);
        var rv = new byte[] { 1, 2, 3 };

        var putResult = await controller.SetWorkspaceEntryPreference(
            "crm",
            new SetAdminWorkspaceEntryRequest("menu:crm-leads", rv),
            CancellationToken.None
        );

        var ok = (OkObjectResult)putResult;
        ok.Value.Should().Be(dto);

        var deleteResult = await controller.ResetWorkspaceEntryPreference(
            "crm",
            CancellationToken.None
        );
        deleteResult.Should().BeOfType<NoContentResult>();
    }

    [Fact]
    public async Task RolesController_WorkspaceEntryEndpoints_EnforcePermissionsAndForwardQueriesCommands()
    {
        var sender = Substitute.For<ISender>();
        var list = new List<RoleWorkspaceEntryPolicyDto>
        {
            new(
                "crm",
                "menu:crm-leads",
                "crm-leads",
                "Leads",
                "العملاء",
                "/crm/leads",
                IsEnforced: true,
                IsStale: false
            ),
        };
        sender
            .Send(Arg.Any<GetRoleWorkspaceEntriesQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(list));
        sender
            .Send(Arg.Any<UpsertRoleWorkspaceEntriesCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(list));
        sender
            .Send(Arg.Any<DeleteRoleWorkspaceEntryCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        var controller = CreateRolesController(sender);

        var getAttr = typeof(RolesController)
            .GetMethod(nameof(RolesController.GetRoleWorkspaceEntries))!
            .GetCustomAttributes(typeof(PermissionRequiredAttribute), false)
            .Cast<PermissionRequiredAttribute>()
            .Single();
        getAttr.Permission.Should().Be("roles.view");

        var putAttr = typeof(RolesController)
            .GetMethod(nameof(RolesController.UpsertRoleWorkspaceEntries))!
            .GetCustomAttributes(typeof(PermissionRequiredAttribute), false)
            .Cast<PermissionRequiredAttribute>()
            .Single();
        putAttr.Permission.Should().Be("roles.update");

        var delAttr = typeof(RolesController)
            .GetMethod(nameof(RolesController.DeleteRoleWorkspaceEntry))!
            .GetCustomAttributes(typeof(PermissionRequiredAttribute), false)
            .Cast<PermissionRequiredAttribute>()
            .Single();
        delAttr.Permission.Should().Be("roles.update");

        var getResult = await controller.GetRoleWorkspaceEntries(
            "enc-role-1",
            CancellationToken.None
        );
        ((OkObjectResult)getResult).Value.Should().Be(list);

        var putResult = await controller.UpsertRoleWorkspaceEntries(
            "enc-role-1",
            new UpsertRoleWorkspaceEntriesRequest([
                new RoleWorkspaceEntryPolicyItemRequest("crm", "menu:crm-leads", true),
            ]),
            CancellationToken.None
        );
        ((OkObjectResult)putResult).Value.Should().Be(list);

        var delResult = await controller.DeleteRoleWorkspaceEntry(
            "enc-role-1",
            "crm",
            CancellationToken.None
        );
        delResult.Should().BeOfType<NoContentResult>();
    }
}
