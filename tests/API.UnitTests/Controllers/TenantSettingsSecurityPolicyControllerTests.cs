using System.Reflection;
using API.Controllers;
using API.Extensions;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using global::Identity.Application.Commands.Menu;
using global::Identity.Application.Commands.Tenant;
using global::Identity.Application.DTOs.Tenant;
using global::Identity.Domain.Enums;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace API.UnitTests.Controllers;

/// <summary>
/// Contract and dispatch verification tests for the split tenant security policy endpoints
/// and encrypted GUID route model bindings introduced by SCRIPE-805.
/// </summary>
public sealed class TenantSettingsSecurityPolicyControllerTests
{
    [Fact]
    public void SecurityPolicyEndpoints_ShouldRequireTenantSecurityPolicyUpdatePermission_AndEncryptedGuidBinder()
    {
        var currentAction = typeof(TenantSettingsController).GetMethod(
            nameof(TenantSettingsController.UpdateSecurityPolicy)
        );
        currentAction.Should().NotBeNull();
        currentAction!
            .GetCustomAttribute<PermissionRequiredAttribute>()!
            .Permission.Should()
            .Be("tenant_security_policy.update");
        currentAction!
            .GetCustomAttribute<HttpPutAttribute>()!
            .Template.Should()
            .Be("security-policy");

        var tenantAction = typeof(TenantsController).GetMethod(
            nameof(TenantsController.UpdateTenantSecurityPolicy)
        );
        tenantAction.Should().NotBeNull();
        tenantAction!
            .GetCustomAttribute<PermissionRequiredAttribute>()!
            .Permission.Should()
            .Be("tenant_security_policy.update");
        tenantAction!
            .GetCustomAttribute<HttpPutAttribute>()!
            .Template.Should()
            .Be("{id}/security-policy");

        var idParam = tenantAction!.GetParameters().First(p => p.Name == "id");
        idParam.ParameterType.Should().Be(typeof(Guid));
        var modelBinder = idParam.GetCustomAttribute<ModelBinderAttribute>();
        modelBinder.Should().NotBeNull();
        modelBinder!.BinderType.Should().Be(typeof(EncryptedGuidModelBinder));

        var deleteOverrideMethod = typeof(MenusController).GetMethod(
            nameof(MenusController.DeleteOverride)
        );
        deleteOverrideMethod.Should().NotBeNull();
        var deleteIdParam = deleteOverrideMethod!.GetParameters().First(p => p.Name == "id");
        deleteIdParam.ParameterType.Should().Be(typeof(string));
        deleteIdParam.GetCustomAttribute<FromRouteAttribute>().Should().NotBeNull();
        deleteIdParam.GetCustomAttribute<ModelBinderAttribute>().Should().BeNull();

        typeof(CustomizationController)
            .GetMethod(nameof(CustomizationController.GetDashboardPresets))!
            .GetCustomAttribute<PermissionRequiredAttribute>()!
            .Permission.Should()
            .Be("tenant_settings.view");
        typeof(CustomizationController)
            .GetMethod(nameof(CustomizationController.SaveDashboardPreset))!
            .GetCustomAttribute<PermissionRequiredAttribute>()!
            .Permission.Should()
            .Be("tenant_settings.update");
        typeof(CustomizationController)
            .GetMethod(nameof(CustomizationController.ApplyDashboardPreset))!
            .GetCustomAttribute<PermissionRequiredAttribute>()!
            .Permission.Should()
            .Be("tenant_settings.update");
        typeof(CustomizationController)
            .GetMethod(nameof(CustomizationController.DeleteDashboardPreset))!
            .GetCustomAttribute<PermissionRequiredAttribute>()!
            .Permission.Should()
            .Be("tenant_settings.update");
    }

    [Fact]
    public async Task TenantSettingsController_UpdateSecurityPolicy_ForwardsRowVersionAndStepUpToken()
    {
        var mediator = Substitute.For<ISender>();
        UpdateCurrentTenantSecurityPolicyCommand? captured = null;
        mediator
            .Send(
                Arg.Do<UpdateCurrentTenantSecurityPolicyCommand>(c => captured = c),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success());

        var controller = new TenantSettingsController(mediator)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

        byte[] rv = [1, 2, 3, 4];
        var result = await controller.UpdateSecurityPolicy(
            new UpdateTenantSecurityPolicyRequest
            {
                PasswordMinLength = 14,
                PasswordExpiryDays = 90,
                Require2FA = true,
                OperationalScopeMode = VenueOperatorScopeMode.Restricted,
                RowVersion = rv,
                StepUpToken = "sudo-tok-123",
            }
        );

        result.Should().BeOfType<NoContentResult>();
        captured.Should().NotBeNull();
        captured!.PasswordMinLength.Should().Be(14);
        captured.PasswordExpiryDays.Should().Be(90);
        captured.Require2FA.Should().Be(true);
        captured.VenueOperatorScopeMode.Should().Be(VenueOperatorScopeMode.Restricted);
        captured.RowVersion.Should().Equal(rv);
        captured.StepUpToken.Should().Be("sudo-tok-123");
    }

    [Fact]
    public async Task TenantsController_UpdateTenantSecurityPolicy_Returns409OnConcurrencyConflict()
    {
        var tenantId = Guid.NewGuid();
        var rowVersion = new byte[] { 9, 9, 9, 9 };
        UpdateTenantSecurityPolicyCommand? captured = null;
        var mediator = Substitute.For<ISender>();
        mediator
            .Send(Arg.Any<UpdateTenantSecurityPolicyCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                captured = ci.Arg<UpdateTenantSecurityPolicyCommand>();
                return Result.Failure(Error.Conflict("CONCURRENCY_CONFLICT", "Stale RowVersion"));
            });

        var controller = new TenantsController(
            mediator,
            Substitute.For<IIdEncryptionService>(),
            Substitute.For<ICurrentUser>(),
            NullLogger<TenantsController>.Instance
        )
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

        var response = await controller.UpdateTenantSecurityPolicy(
            tenantId,
            new UpdateTenantSecurityPolicyRequest
            {
                PasswordMinLength = 12,
                RowVersion = rowVersion,
                StepUpToken = "sudo-tok-409",
            }
        );

        response.Should().BeOfType<ObjectResult>();
        var obj = (ObjectResult)response;
        obj.StatusCode.Should().Be(StatusCodes.Status409Conflict);
        captured.Should().NotBeNull();
        captured!.TenantId.Should().Be(tenantId);
        captured.RowVersion.Should().Equal(rowVersion);
        captured.StepUpToken.Should().Be("sudo-tok-409");
    }

    [Fact]
    public async Task MenusController_DeleteOverride_Returns400OnInvalidOrEmptyId_AndDispatchesDecryptedGuid()
    {
        var expectedId = Guid.NewGuid();
        DeleteMenuOverrideCommand? captured = null;
        var mediator = Substitute.For<ISender>();
        mediator
            .Send(Arg.Any<DeleteMenuOverrideCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                captured = ci.Arg<DeleteMenuOverrideCommand>();
                return Result.Success();
            });
        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt("enc-override-id").Returns(expectedId);
        idEncryption.TryDecrypt("bad-token").Returns((Guid?)null);

        var controller = new MenusController(mediator, idEncryption)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

        var emptyRes = await controller.DeleteOverride("");
        emptyRes.Should().BeOfType<BadRequestObjectResult>();
        var invalidRes = await controller.DeleteOverride("bad-token");
        invalidRes.Should().BeOfType<BadRequestObjectResult>();
        await mediator
            .DidNotReceive()
            .Send(Arg.Any<DeleteMenuOverrideCommand>(), Arg.Any<CancellationToken>());

        var okRes = await controller.DeleteOverride("enc-override-id");
        okRes.Should().BeOfType<OkObjectResult>();
        captured.Should().NotBeNull();
        captured!.Id.Should().Be(expectedId);
    }
}
