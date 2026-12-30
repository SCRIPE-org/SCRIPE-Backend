using API.Controllers;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using global::Identity.Application.Commands.Menu;
using global::Identity.Application.Commands.Tenant;
using global::Identity.Application.DTOs.Menu;
using global::Identity.Application.DTOs.Tenant;
using global::Identity.Application.Queries.Menu;
using global::Identity.Domain.Entities;
using global::Identity.Domain.Enums;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace API.UnitTests.Controllers;

/// <summary>
/// Negative security tests for customization branding firewall (VETO-825-01 / F-SEC-001)
/// and menu override/tree mutation lockdown (VETO-825-04 / F-SEC-003).
/// </summary>
public sealed class CustomizationAndMenuContainmentControllerTests
{
    [Theory]
    [InlineData(nameof(CustomizationController.GetCurrentUserSettings), "GET")]
    [InlineData(nameof(CustomizationController.UpdateCurrentUserSettings), "PUT")]
    public void PersonalSettingsUseOperationalRouteAndRequireUserAccess(string method, string verb)
    {
        var controller = typeof(CustomizationController);
        var route = Assert.Single(
            controller
                .GetMethod(method)!
                .GetCustomAttributes(false)
                .OfType<Microsoft.AspNetCore.Mvc.Routing.HttpMethodAttribute>()
        );
        Assert.Equal("users/settings", route.Template);
        Assert.Equal(verb, Assert.Single(route.HttpMethods));
        Assert.True(
            controller.IsDefined(typeof(Core.Application.Authorization.OperationalUserOnlyAttribute), true)
        );
    }

    public static IEnumerable<object[]> RestrictedBrandingRequests()
    {
        yield return [new UpdateTenantSettingsRequest { Require2FA = false }];
        yield return [new UpdateTenantSettingsRequest { PasswordMinLength = 6 }];
        yield return [new UpdateTenantSettingsRequest { PasswordRequireUppercase = false }];
        yield return [new UpdateTenantSettingsRequest { PasswordRequireLowercase = false }];
        yield return [new UpdateTenantSettingsRequest { PasswordRequireNumber = false }];
        yield return [new UpdateTenantSettingsRequest { PasswordRequireSpecial = false }];
        yield return [new UpdateTenantSettingsRequest { PasswordHistoryCount = 0 }];
        yield return [new UpdateTenantSettingsRequest { CheckBreachedPasswords = false }];
        yield return [new UpdateTenantSettingsRequest { PasswordExpiryDays = 0 }];
        yield return [new UpdateTenantSettingsRequest { LoginLockoutThreshold = 100 }];
        yield return [new UpdateTenantSettingsRequest { LoginLockoutMinutes = 1 }];
        yield return [new UpdateTenantSettingsRequest { IdentityProviderMode = "custom" }];
        yield return
        [
            new UpdateTenantSettingsRequest
            {
                AuthenticationMode = TenantAuthenticationMode.SsoOnly,
            },
        ];
        yield return [new UpdateTenantSettingsRequest { AllowOwnerBreakGlassLocalLogin = true }];
        yield return
        [
            new UpdateTenantSettingsRequest
            {
                VenueOperatorScopeMode = VenueOperatorScopeMode.Restricted,
            },
        ];
        yield return
        [
            new UpdateTenantSettingsRequest
            {
                OperationalScopeMode = VenueOperatorScopeMode.Restricted,
            },
        ];
        yield return [new UpdateTenantSettingsRequest { MaxUsers = 999 }];
        yield return [new UpdateTenantSettingsRequest { MaxRoles = 999 }];
        yield return [new UpdateTenantSettingsRequest { MaxSubTenants = 999 }];
        yield return [new UpdateTenantSettingsRequest { AuditRetentionDays = 1 }];
        yield return [new UpdateTenantSettingsRequest { AuditEnabled = false }];
    }

    [Theory]
    [MemberData(nameof(RestrictedBrandingRequests))]
    public async Task UpdateCurrentTenantSettings_RejectsRestrictedFieldsWith403_WithoutDispatch(
        UpdateTenantSettingsRequest request
    )
    {
        var mediator = Substitute.For<ISender>();
        var controller = new CustomizationController(
            mediator,
            Substitute.For<IIdEncryptionService>(),
            Substitute.For<IDownloadService>(),
            NullLogger<CustomizationController>.Instance
        )
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

        var result = await controller.UpdateCurrentTenantSettings(request);

        result.Should().BeOfType<ObjectResult>();
        ((ObjectResult)result).StatusCode.Should().Be(StatusCodes.Status403Forbidden);
        await mediator
            .DidNotReceive()
            .Send(Arg.Any<UpdateCurrentTenantSettingsCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateCurrentTenantSettings_AllowsBrandingOnlyPayload_WithNullRestrictedFields()
    {
        UpdateCurrentTenantSettingsCommand? captured = null;
        var mediator = Substitute.For<ISender>();
        mediator
            .Send(
                Arg.Do<UpdateCurrentTenantSettingsCommand>(c => captured = c),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success());

        var controller = new CustomizationController(
            mediator,
            Substitute.For<IIdEncryptionService>(),
            Substitute.For<IDownloadService>(),
            NullLogger<CustomizationController>.Instance
        )
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

        var rowVersion = new byte[] { 1, 2, 3, 4 };
        var result = await controller.UpdateCurrentTenantSettings(
            new UpdateTenantSettingsRequest
            {
                CompanyName = "Acme Club",
                PrimaryColor = "#112233",
                TermsOfServiceUrl = "/terms",
                RowVersion = rowVersion,
            }
        );

        result.Should().BeOfType<NoContentResult>();
        captured.Should().NotBeNull();
        captured!.CompanyName.Should().Be("Acme Club");
        captured.PrimaryColor.Should().Be("#112233");
        captured.TermsOfServiceUrl.Should().Be("/terms");
        captured.RowVersion.Should().Equal(rowVersion);
        captured.EnforceStrictStepUp.Should().BeFalse();
        captured.MaxUsers.Should().BeNull();
        captured.MaxRoles.Should().BeNull();
        captured.MaxSubTenants.Should().BeNull();
        captured.AuditEnabled.Should().BeNull();
        captured.AuditRetentionDays.Should().BeNull();
    }

    [Fact]
    public async Task MenusController_RetiredAndDeferredCustomizationMutations_Return410Gone_WithoutDispatch()
    {
        var mediator = Substitute.For<ISender>();
        var idEncryption = Substitute.For<IIdEncryptionService>();
        var controller = new MenusController(mediator, idEncryption)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

        var results = new[]
        {
            await controller.SaveOverride(),
            await controller.DeleteOverride("enc-override"),
            await controller.Reorder(),
            await controller.Create(),
            await controller.Update("enc-item"),
            await controller.Delete("enc-item"),
        };

        foreach (var result in results)
        {
            result.Should().BeOfType<ObjectResult>();
            ((ObjectResult)result).StatusCode.Should().Be(StatusCodes.Status410Gone);
        }

        // Verify retired/deferred 410 actions declare zero [FromBody] parameters so invalid or
        // missing JSON bodies return 410 Gone rather than 400 Bad Request from [ApiController].
        foreach (
            var actionName in new[]
            {
                nameof(MenusController.Create),
                nameof(MenusController.Update),
                nameof(MenusController.Reorder),
                nameof(MenusController.SaveOverride),
            }
        )
        {
            var method = typeof(MenusController).GetMethod(actionName);
            method.Should().NotBeNull();
            method!
                .GetParameters()
                .Any(p => p.IsDefined(typeof(FromBodyAttribute), inherit: false))
                .Should()
                .BeFalse();
        }

        await mediator
            .DidNotReceive()
            .Send(Arg.Any<ReorderMenuItemsCommand>(), Arg.Any<CancellationToken>());
        await mediator
            .DidNotReceive()
            .Send(Arg.Any<CreateMenuItemCommand>(), Arg.Any<CancellationToken>());
        await mediator
            .DidNotReceive()
            .Send(Arg.Any<UpdateMenuItemCommand>(), Arg.Any<CancellationToken>());
        await mediator
            .DidNotReceive()
            .Send(Arg.Any<DeleteMenuItemCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task MenusController_ReadAndRoleVisibilityEndpoints_RemainOperational()
    {
        var roleId = Guid.NewGuid();
        var menuItemId = Guid.NewGuid();
        var mediator = Substitute.For<ISender>();
        mediator
            .Send(Arg.Any<GetAllMenuItemsQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<MenuItemResponse>>([]));
        mediator
            .Send(Arg.Any<SetRoleMenuVisibilityCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt("enc-role").Returns(roleId);
        idEncryption.TryDecrypt("enc-menu").Returns(menuItemId);

        var controller = new MenusController(mediator, idEncryption)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

        var getAllRes = await controller.GetAll();
        getAllRes.Should().BeOfType<OkObjectResult>();

        var roleVisRes = await controller.SetRoleMenuVisibility(
            new SetRoleMenuVisibilityRequest("enc-role", "enc-menu", true)
        );
        roleVisRes.Should().BeOfType<OkObjectResult>();
        await mediator
            .Received(1)
            .Send(
                Arg.Is<SetRoleMenuVisibilityCommand>(c =>
                    c.RoleId == roleId && c.MenuItemId == menuItemId && c.IsVisible
                ),
                Arg.Any<CancellationToken>()
            );
    }
}
