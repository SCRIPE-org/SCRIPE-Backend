using API.Controllers;
using API.Helpers;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.Commands.Role;
using Identity.Application.DTOs.Role;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;

namespace API.UnitTests.Controllers;

/// <summary>
/// Verifies <see cref="RolesController"/> forwards landing policy fields into Role commands.
/// </summary>
public sealed class RolesControllerLandingTests
{
    private static RolesController CreateController(
        ISender sender,
        IIdEncryptionService? idEncryption = null,
        ICurrentUser? currentUser = null
    )
    {
        var controller = new RolesController(
            sender,
            idEncryption ?? Substitute.For<IIdEncryptionService>(),
            currentUser ?? Substitute.For<ICurrentUser>()
        );
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext(),
        };
        return controller;
    }

    [Fact]
    public async Task CreateRole_ForwardsDefaultLandingTargetAndIsLandingEnforced()
    {
        var sender = Substitute.For<ISender>();
        CreateRoleCommand? captured = null;
        sender
            .Send(Arg.Do<CreateRoleCommand>(c => captured = c), Arg.Any<CancellationToken>())
            .Returns(Result.Success("enc-role-1"));

        var controller = CreateController(sender);
        var request = new CreateRoleRequest(
            "Sales",
            "المبيعات",
            "SALES",
            null,
            null,
            "enc-tenant-1",
            10,
            "menu:crm-leads",
            true
        );

        var result = await controller.CreateRole(request);

        result.Should().BeOfType<CreatedResult>();
        captured.Should().NotBeNull();
        captured!.DefaultLandingTarget.Should().Be("menu:crm-leads");
        captured.IsLandingEnforced.Should().BeTrue();
    }

    [Fact]
    public async Task CreateCurrentTenantRole_ForwardsDefaultLandingTargetAndIsLandingEnforced()
    {
        var sender = Substitute.For<ISender>();
        CreateRoleCommand? captured = null;
        sender
            .Send(Arg.Do<CreateRoleCommand>(c => captured = c), Arg.Any<CancellationToken>())
            .Returns(Result.Success("enc-role-2"));

        var tenantId = Guid.NewGuid();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.Encrypt(tenantId).Returns("enc-tenant");

        var controller = CreateController(sender, idEncryption, currentUser);
        var request = new CreateCurrentTenantRoleRequest(
            "Venue Host",
            "مضيف",
            "HOST",
            null,
            null,
            15,
            "workspace:venue",
            true
        );

        var result = await controller.CreateCurrentTenantRole(request);

        result.Should().BeOfType<CreatedResult>();
        captured.Should().NotBeNull();
        captured!.TenantId.Should().Be("enc-tenant");
        captured.DefaultLandingTarget.Should().Be("workspace:venue");
        captured.IsLandingEnforced.Should().BeTrue();
    }

    [Fact]
    public async Task UpdateRole_ForwardsDefaultLandingTargetAndIsLandingEnforced()
    {
        var sender = Substitute.For<ISender>();
        UpdateRoleCommand? captured = null;
        sender
            .Send(Arg.Do<UpdateRoleCommand>(c => captured = c), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        var controller = CreateController(sender);
        var rowVersion = new byte[] { 1, 2, 3, 4 };
        var request = new UpdateRoleRequest("Updated", "محدث", null, null, 20, "overview", false)
        {
            RowVersion = rowVersion,
        };

        var result = await controller.UpdateRole("enc-role-1", request);

        result.Should().BeOfType<NoContentResult>();
        captured.Should().NotBeNull();
        captured!.DefaultLandingTarget.Should().Be("overview");
        captured.IsLandingEnforced.Should().BeFalse();
        captured.RowVersion.Should().Equal(rowVersion);
    }

    [Fact]
    public async Task CreateRole_ForwardsInitialPermissionsAndSudoToken()
    {
        var sender = Substitute.For<ISender>();
        CreateRoleCommand? captured = null;
        sender
            .Send(Arg.Do<CreateRoleCommand>(c => captured = c), Arg.Any<CancellationToken>())
            .Returns(Result.Success("enc-role-2"));

        var controller = CreateController(sender);
        controller.ControllerContext.HttpContext.Request.Headers["X-Sudo-Token"] = "sudo-jwt-123";
        var assignments = new[]
        {
            new PermissionAssignment("enc-perm-1", "own_tenant", ["salary"]),
        };
        var request = new CreateRoleRequest(
            "CRM Manager",
            "مدير علاقات",
            "CRM_MGR",
            null,
            null,
            "enc-tenant",
            15,
            "workspace:crm",
            true,
            new[] { "enc-perm-2" },
            assignments
        );

        var result = await controller.CreateRole(request);

        result.Should().BeOfType<CreatedResult>();
        captured.Should().NotBeNull();
        captured!.HasInitialPermissions.Should().BeTrue();
        captured.EnforceStrictStepUp.Should().BeTrue();
        captured.StepUpToken.Should().Be("sudo-jwt-123");
        captured.PermissionIds.Should().Equal("enc-perm-2");
        captured.Permissions.Should().Equal(assignments);
    }

    [Fact]
    public async Task CreateCurrentTenantRole_ForwardsInitialPermissionsAndSudoToken()
    {
        var sender = Substitute.For<ISender>();
        CreateRoleCommand? captured = null;
        sender
            .Send(Arg.Do<CreateRoleCommand>(c => captured = c), Arg.Any<CancellationToken>())
            .Returns(Result.Success("enc-role-3"));

        var tenantId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var enc = Substitute.For<IIdEncryptionService>();
        enc.Encrypt(tenantId).Returns("enc-tenant");
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);

        var controller = CreateController(sender, enc, currentUser);
        controller.ControllerContext.HttpContext.Request.Headers["X-Sudo-Token"] = "sudo-jwt-456";
        var request = new CreateCurrentTenantRoleRequest(
            "Analyst",
            "محلل",
            "ANALYST",
            null,
            null,
            25,
            null,
            false,
            new[] { "enc-perm-1" },
            null
        );

        var result = await controller.CreateCurrentTenantRole(request);

        result.Should().BeOfType<CreatedResult>();
        captured.Should().NotBeNull();
        captured!.TenantId.Should().Be("enc-tenant");
        captured.HasInitialPermissions.Should().BeTrue();
        captured.EnforceStrictStepUp.Should().BeTrue();
        captured.StepUpToken.Should().Be("sudo-jwt-456");
        captured.PermissionIds.Should().Equal("enc-perm-1");
    }

    [Fact]
    public async Task DeleteRole_ForwardsFallbackRoleId()
    {
        var sender = Substitute.For<ISender>();
        DeleteRoleCommand? captured = null;
        sender
            .Send(Arg.Do<DeleteRoleCommand>(c => captured = c), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        var controller = CreateController(sender);
        var result = await controller.DeleteRole("enc-role-1", "enc-fallback-9");

        result.Should().BeOfType<NoContentResult>();
        captured.Should().NotBeNull();
        captured!.Id.Should().Be("enc-role-1");
        captured.FallbackRoleId.Should().Be("enc-fallback-9");
    }

    [Fact]
    public async Task RemovePermission_ForwardsSudoToken()
    {
        var sender = Substitute.For<ISender>();
        RemovePermissionFromRoleCommand? captured = null;
        sender
            .Send(
                Arg.Do<RemovePermissionFromRoleCommand>(c => captured = c),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success());

        var controller = CreateController(sender);
        controller.ControllerContext.HttpContext.Request.Headers["X-Sudo-Token"] = "sudo-rem-1";

        var result = await controller.RemovePermission("enc-role-1", "enc-perm-1");

        result.Should().BeOfType<NoContentResult>();
        captured.Should().NotBeNull();
        captured!.RoleId.Should().Be("enc-role-1");
        captured.PermissionId.Should().Be("enc-perm-1");
        captured.StepUpToken.Should().Be("sudo-rem-1");
    }

    [Fact]
    public async Task BulkDeleteRoles_DecryptsIdsStrictlyAndFailsClosedOnInvalidId()
    {
        var sender = Substitute.For<ISender>();
        BulkDeleteRolesCommand? captured = null;
        sender
            .Send(Arg.Do<BulkDeleteRolesCommand>(c => captured = c), Arg.Any<CancellationToken>())
            .Returns(Result.Success(2));

        var r1 = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var r2 = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("enc-r1").Returns(r1);
        enc.TryDecrypt("enc-r2").Returns(r2);

        var controller = CreateController(sender, enc);
        var okResult = await controller.BulkDeleteRoles(new BulkIdsRequest(["enc-r1", "enc-r2"]));

        okResult.Should().BeOfType<OkObjectResult>();
        ((OkObjectResult)okResult).Value.Should().Be(2);
        captured.Should().NotBeNull();
        captured!.Ids.Should().Equal(r1, r2);

        var badSender = Substitute.For<ISender>();
        var badController = CreateController(badSender, enc);
        var badResult = await badController.BulkDeleteRoles(
            new BulkIdsRequest(["enc-r1", "bad-id"])
        );

        badResult.Should().NotBeOfType<OkObjectResult>();
        await badSender
            .DidNotReceive()
            .Send(Arg.Any<BulkDeleteRolesCommand>(), Arg.Any<CancellationToken>());
    }
}
