using API.Controllers;
using API.Helpers;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.Commands.Admin;
using Identity.Application.Commands.Tenant;
using Identity.Application.Commands.UserGroup;
using Identity.Application.DTOs.Admin;
using Identity.Application.DTOs.Tenant;
using Identity.Application.DTOs.UserGroup;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace API.UnitTests.Controllers;

/// <summary>
/// Verifies Identity and Tenancy controllers forward optimistic concurrency <c>RowVersion</c>
/// tokens onto commands and fail closed on malformed bulk admin IDs.
/// </summary>
public sealed class UserGroupsConcurrencyForwardingTests
{
    [Fact]
    public async Task SetRoles_ForwardsRowVersionToCommand()
    {
        var mediator = Substitute.For<ISender>();
        SetGroupRolesCommand? captured = null;
        mediator
            .Send(Arg.Do<SetGroupRolesCommand>(cmd => captured = cmd), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        var controller = new UserGroupsController(
            mediator,
            Substitute.For<IIdEncryptionService>(),
            Substitute.For<ICurrentUser>()
        );

        byte[] rowVersion = [1, 2, 3, 4, 5, 6, 7, 8];
        var actionResult = await controller.SetRoles(
            "enc-group",
            new SetGroupRolesRequest(["enc-role-1"]) { RowVersion = rowVersion }
        );

        actionResult.Should().BeOfType<NoContentResult>();
        captured.Should().NotBeNull();
        captured!.GroupId.Should().Be("enc-group");
        captured.RoleIds.Should().Equal(["enc-role-1"]);
        captured.RowVersion.Should().Equal(rowVersion);
    }

    [Fact]
    public async Task SetRestrictions_ForwardsRowVersionToCommand()
    {
        var mediator = Substitute.For<ISender>();
        SetGroupRestrictionsCommand? captured = null;
        mediator
            .Send(
                Arg.Do<SetGroupRestrictionsCommand>(cmd => captured = cmd),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success());

        var controller = new UserGroupsController(
            mediator,
            Substitute.For<IIdEncryptionService>(),
            Substitute.For<ICurrentUser>()
        );

        byte[] rowVersion = [9, 8, 7, 6, 5, 4, 3, 2];
        var actionResult = await controller.SetRestrictions(
            "enc-group",
            new SetGroupRestrictionsRequest([
                new GroupRestrictionDto("crm.opportunities", ["amount"]),
            ])
            {
                RowVersion = rowVersion,
            }
        );

        actionResult.Should().BeOfType<NoContentResult>();
        captured.Should().NotBeNull();
        captured!.GroupId.Should().Be("enc-group");
        captured.RowVersion.Should().Equal(rowVersion);
        captured.Restrictions.Should().HaveCount(1);
        captured.Restrictions[0].PermissionCode.Should().Be("crm.opportunities");
    }

    [Fact]
    public async Task UpdateUserGroup_ForwardsRowVersionToCommand()
    {
        var mediator = Substitute.For<ISender>();
        UpdateUserGroupCommand? captured = null;
        mediator
            .Send(
                Arg.Do<UpdateUserGroupCommand>(cmd => captured = cmd),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success());

        var controller = new UserGroupsController(
            mediator,
            Substitute.For<IIdEncryptionService>(),
            Substitute.For<ICurrentUser>()
        );
        byte[] rowVersion = [4, 5, 6, 7];

        var actionResult = await controller.UpdateUserGroup(
            "enc-group",
            new UpdateUserGroupRequest("Ops", "عمليات", null, null, ["r1"], true)
            {
                RowVersion = rowVersion,
            }
        );

        actionResult.Should().BeOfType<NoContentResult>();
        captured.Should().NotBeNull();
        captured!.RowVersion.Should().Equal(rowVersion);
    }

    [Fact]
    public async Task AdminsController_UpdateAdmin_ForwardsRowVersion_AndBulkDeleteFailsClosedOnBadId()
    {
        var mediator = Substitute.For<ISender>();
        UpdateAdminCommand? captured = null;
        mediator
            .Send(Arg.Do<UpdateAdminCommand>(cmd => captured = cmd), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("bad-id").Returns((Guid?)null);

        var controller = new AdminsController(
            mediator,
            Substitute.For<IStreamSender>(),
            enc,
            Substitute.For<ICurrentUser>()
        );
        byte[] rowVersion = [7, 6, 5, 4];

        var updateResult = await controller.UpdateAdmin(
            "enc-admin",
            new UpdateAdminRequest("A", "B", null, null, null, true) { RowVersion = rowVersion }
        );
        updateResult.Should().BeOfType<NoContentResult>();
        captured.Should().NotBeNull();
        captured!.RowVersion.Should().Equal(rowVersion);

        var bulkResult = await controller.BulkDelete(new BulkIdsRequest(["bad-id"]));
        bulkResult.Should().BeOfType<ObjectResult>();
        ((ObjectResult)bulkResult).StatusCode.Should().Be(422);
        await mediator
            .DidNotReceive()
            .Send(Arg.Any<BulkDeleteAdminsCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task TenantsController_UpdateTenantAndPermissions_ForwardRowVersion()
    {
        var mediator = Substitute.For<ISender>();
        UpdateTenantCommand? capturedTenant = null;
        UpdateTenantPermissionsCommand? capturedPerms = null;
        mediator
            .Send(
                Arg.Do<UpdateTenantCommand>(cmd => capturedTenant = cmd),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success());
        mediator
            .Send(
                Arg.Do<UpdateTenantPermissionsCommand>(cmd => capturedPerms = cmd),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success());

        var controller = new TenantsController(
            mediator,
            Substitute.For<IIdEncryptionService>(),
            Substitute.For<ICurrentUser>(),
            NullLogger<TenantsController>.Instance
        );
        byte[] v1 = [1, 1, 1, 1];
        byte[] v2 = [2, 2, 2, 2];

        var r1 = await controller.UpdateTenant(
            "enc-tenant",
            new UpdateTenantRequest("Acme", null, null, true) { RowVersion = v1 }
        );
        var r2 = await controller.UpdateTenantPermissions(
            "enc-tenant",
            new UpdateTenantPermissionsRequest(["p1"]) { RowVersion = v2 }
        );

        r1.Should().BeOfType<NoContentResult>();
        r2.Should().BeOfType<NoContentResult>();
        capturedTenant!.RowVersion.Should().Equal(v1);
        capturedPerms!.RowVersion.Should().Equal(v2);
    }
}
