using API.Controllers;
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
        var request = new UpdateRoleRequest(
            "Updated",
            "محدث",
            null,
            null,
            20,
            "overview",
            false
        )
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
}
