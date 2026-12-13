using API.Controllers.Plugins;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Plugins;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Plugins.Application.Commands.ForwardPluginGatewayRequest;
using Xunit;

namespace Plugins.Application.Tests;

/// <summary>
/// Verifies <see cref="PluginGatewayController"/> and <see cref="ForwardPluginGatewayRequestCommandHandler"/>
/// enforce Plugins.Enabled feature gating before forwarding any request to remote Tier 2 plugins.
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

        var handler = new ForwardPluginGatewayRequestCommandHandler(
            gateway,
            currentUser,
            idEncryption,
            featureChecker,
            Substitute.For<ILogger<ForwardPluginGatewayRequestCommandHandler>>()
        );
        var mediator = Substitute.For<ISender>();
        mediator
            .Send(Arg.Any<ForwardPluginGatewayRequestCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                handler.Handle(
                    ci.Arg<ForwardPluginGatewayRequestCommand>(),
                    ci.Arg<CancellationToken>()
                )
            );

        return new PluginGatewayController(mediator);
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

    [Fact]
    public async Task Forward_WhenPluginReturns400_PreservesHttp400StatusCode()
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
            .Returns(new PluginApiResponse(400, null, false, "Upstream bad request"));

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
        objectResult.StatusCode.Should().Be(StatusCodes.Status400BadRequest);
    }
}
