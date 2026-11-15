using System.Reflection;
using API.Controllers.Plugins;
using AwesomeAssertions;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using TestCommon.Authorization;

namespace Plugins.Application.Tests.Controllers;

public sealed class PluginContextControllerTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid UserId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    [Fact]
    public void Actions_ShouldAllCarryUserOnlyAttribute()
    {
        var controllerType = typeof(PluginContextController);
        foreach (var methodName in new[] { "GetTenantContext", "GetUserContext", "GetFeatures" })
        {
            var method = controllerType.GetMethod(methodName);
            method.Should().NotBeNull();
            method!.GetCustomAttribute<UserOnlyAttribute>().Should().NotBeNull(
                $"{methodName} must enforce [UserOnly]"
            );
        }
    }

    [Fact]
    public async Task Endpoints_WhenTenantContextMissing_Return401()
    {
        var caller = FakeCurrentUser.Authenticated().WithId(UserId);
        var featureChecker = Substitute.For<IFeatureChecker>();
        var controller = new PluginContextController(caller, featureChecker);

        var tenantRes = await controller.GetTenantContext(CancellationToken.None) as ObjectResult;
        var userRes = await controller.GetUserContext(CancellationToken.None) as ObjectResult;
        var featuresRes = await controller.GetFeatures(CancellationToken.None) as ObjectResult;

        tenantRes?.StatusCode.Should().Be(StatusCodes.Status401Unauthorized);
        userRes?.StatusCode.Should().Be(StatusCodes.Status401Unauthorized);
        featuresRes?.StatusCode.Should().Be(StatusCodes.Status401Unauthorized);
    }

    [Fact]
    public async Task Endpoints_WhenPluginsFeatureDisabled_Return403()
    {
        var caller = FakeCurrentUser.Authenticated().WithId(UserId).ForTenant(TenantA);
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(TenantA, "Plugins.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);

        var controller = new PluginContextController(caller, featureChecker);

        var tenantRes = await controller.GetTenantContext(CancellationToken.None) as ObjectResult;
        var userRes = await controller.GetUserContext(CancellationToken.None) as ObjectResult;
        var featuresRes = await controller.GetFeatures(CancellationToken.None) as ObjectResult;

        tenantRes?.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
        userRes?.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
        featuresRes?.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
    }

    [Fact]
    public async Task Endpoints_WhenPluginsFeatureEnabledAndValidTenant_Return200()
    {
        var caller = FakeCurrentUser.Authenticated().WithId(UserId).ForTenant(TenantA);
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(TenantA, "Plugins.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);

        var controller = new PluginContextController(caller, featureChecker);

        var tenantRes = await controller.GetTenantContext(CancellationToken.None);
        var userRes = await controller.GetUserContext(CancellationToken.None);
        var featuresRes = await controller.GetFeatures(CancellationToken.None);

        tenantRes.Should().BeOfType<OkObjectResult>();
        userRes.Should().BeOfType<OkObjectResult>();
        featuresRes.Should().BeOfType<OkObjectResult>();
    }
}
