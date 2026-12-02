using API.Controllers.Plugins;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Plugins;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace Plugins.Application.Tests;

/// <summary>
/// PluginGatewayController.Forward calls IPluginGateway.ForwardAsync directly -- it never
/// goes through the AstraFlow Mediator pipeline, so FeatureCheckBehavior (which enforces
/// IRequireFeature on Mediator commands/queries) never runs for this action. The action had
/// no feature-gate check of its own: any authenticated user with an EffectiveTenantId and a
/// valid encrypted installationId pointing at an existing PluginInstallation row could reach
/// a Tier 2 plugin's remote server regardless of whether Plugins.Enabled is true for their
/// tenant/edition -- e.g. a tenant downgraded off a plan that includes Plugins, but who still
/// holds a stale PluginInstallation row from before the downgrade.
/// </summary>
public sealed class PluginGatewayControllerTests
{
    private static PluginGatewayController BuildController(
        IPluginGateway gateway,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker
    )
    {
        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt(Arg.Any<string>()).Returns(Guid.NewGuid());

        return new PluginGatewayController(
            gateway,
            currentUser,
            idEncryption,
            featureChecker,
            Substitute.For<ILogger<PluginGatewayController>>()
        );
    }

    [Fact]
    public async Task Forward_WhenPluginsFeatureIsDisabledForTenant_Returns403_AndNeverCallsGateway()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.EffectiveTenantId.Returns(tenantId);

        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(tenantId, "Plugins.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);

        var gateway = Substitute.For<IPluginGateway>();

        var controller = BuildController(gateway, currentUser, featureChecker);
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext(),
        };

        var result = await controller.Forward(
            "encrypted-installation-id",
            "some/path",
            CancellationToken.None
        );

        var objectResult = result.Should().BeAssignableToAndWhich<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
        await gateway.DidNotReceiveWithAnyArgs().ForwardAsync(default!, default);
    }

    [Fact]
    public async Task Forward_WhenPluginsFeatureIsEnabledForTenant_CallsGateway()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.EffectiveTenantId.Returns(tenantId);

        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(tenantId, "Plugins.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);

        var gateway = Substitute.For<IPluginGateway>();
        gateway
            .ForwardAsync(Arg.Any<PluginApiRequest>(), Arg.Any<CancellationToken>())
            .Returns(new PluginApiResponse(200, "{}", true, null));

        var controller = BuildController(gateway, currentUser, featureChecker);
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext(),
        };

        var result = await controller.Forward(
            "encrypted-installation-id",
            "some/path",
            CancellationToken.None
        );

        result.Should().BeAssignableTo<ContentResult>();
        await gateway
            .Received(1)
            .ForwardAsync(Arg.Any<PluginApiRequest>(), Arg.Any<CancellationToken>());
    }
}
