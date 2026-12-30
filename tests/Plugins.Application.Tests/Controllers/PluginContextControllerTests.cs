using System.Reflection;
using API.Controllers.Plugins;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Plugins.Application.Abstractions;
using Plugins.Application.Queries.GetPluginContext;
using Plugins.Domain.Entities;
using Plugins.Domain.Enums;
using Plugins.Domain.Interfaces;
using TestCommon.Authorization;

namespace Plugins.Application.Tests.Controllers;

public sealed class PluginContextControllerTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid UserId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid InstallationId = Guid.Parse(
        "22222222-2222-2222-2222-222222222222"
    );

    private static ICurrentUser CreatePluginCaller(Guid tenantId, Guid installationId)
    {
        var caller = Substitute.For<ICurrentUser>();
        caller.IsAuthenticated.Returns(true);
        caller.Id.Returns(installationId);
        caller.Username.Returns("plugin-instance");
        caller.ContextTenantId.Returns(tenantId);
        caller.EffectiveTenantId.Returns(tenantId);
        caller.TenantId.Returns(tenantId);
        caller.GetClaim("plugin_token").Returns("true");
        caller.GetClaim("scope").Returns("plugin-api");
        caller.GetClaim("installation_id").Returns(installationId.ToString());
        return caller;
    }

    private static IPluginInstallationRepository CreateAuthorizedRepo(
        Guid tenantId,
        Guid installationId
    )
    {
        var repo = Substitute.For<IPluginInstallationRepository>();
        repo.GetByIdAsync(installationId, Arg.Any<CancellationToken>())
            .Returns(
                new PluginInstallation
                {
                    Id = installationId,
                    TenantId = tenantId,
                    Status = InstallationStatus.Active,
                    PermissionGrants =
                    [
                        new PluginPermissionGrant
                        {
                            Id = Guid.NewGuid(),
                            PluginInstallationId = installationId,
                            TenantId = tenantId,
                            Permission = PluginRuntimePermissions.ContextRead,
                            GrantedByUserId = UserId,
                        },
                    ],
                }
            );
        return repo;
    }

    [Fact]
    public void Actions_ShouldAllCarryPluginTokenOnlyAttribute()
    {
        var controllerType = typeof(PluginContextController);
        foreach (var methodName in new[] { "GetTenantContext", "GetUserContext", "GetFeatures" })
        {
            var method = controllerType.GetMethod(methodName);
            method.Should().NotBeNull();
            method!.GetCustomAttribute<PluginTokenOnlyAttribute>().Should().NotBeNull();
        }
    }

    [Fact]
    public async Task Endpoints_WhenTenantContextMissing_Return401()
    {
        var caller = FakeCurrentUser.Authenticated().WithId(UserId);
        var featureChecker = Substitute.For<IFeatureChecker>();
        var installationRepo = Substitute.For<IPluginInstallationRepository>();
        var handler = new GetPluginContextQueryHandler(caller, featureChecker, installationRepo);

        var tenantRes = await handler.Handle(
            new GetPluginContextQuery(PluginContextKind.Tenant),
            CancellationToken.None
        );
        var userRes = await handler.Handle(
            new GetPluginContextQuery(PluginContextKind.User),
            CancellationToken.None
        );
        var featuresRes = await handler.Handle(
            new GetPluginContextQuery(PluginContextKind.Features),
            CancellationToken.None
        );

        tenantRes.IsFailure.Should().BeTrue();
        tenantRes.Error.Type.Should().Be(ErrorType.Unauthorized);
        userRes.IsFailure.Should().BeTrue();
        userRes.Error.Type.Should().Be(ErrorType.Unauthorized);
        featuresRes.IsFailure.Should().BeTrue();
        featuresRes.Error.Type.Should().Be(ErrorType.Unauthorized);
    }

    [Fact]
    public async Task Endpoints_WhenPluginsFeatureDisabled_Return403()
    {
        var caller = CreatePluginCaller(TenantA, InstallationId);
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(TenantA, "Plugins.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);

        var handler = new GetPluginContextQueryHandler(
            caller,
            featureChecker,
            CreateAuthorizedRepo(TenantA, InstallationId)
        );

        var tenantRes = await handler.Handle(
            new GetPluginContextQuery(PluginContextKind.Tenant),
            CancellationToken.None
        );
        var userRes = await handler.Handle(
            new GetPluginContextQuery(PluginContextKind.User),
            CancellationToken.None
        );
        var featuresRes = await handler.Handle(
            new GetPluginContextQuery(PluginContextKind.Features),
            CancellationToken.None
        );

        tenantRes.Error.Type.Should().Be(ErrorType.Forbidden);
        userRes.Error.Type.Should().Be(ErrorType.Forbidden);
        featuresRes.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    public async Task Endpoints_WhenPluginsFeatureEnabledAndValidTenant_Return200()
    {
        var caller = CreatePluginCaller(TenantA, InstallationId);
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(TenantA, "Plugins.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);

        var handler = new GetPluginContextQueryHandler(
            caller,
            featureChecker,
            CreateAuthorizedRepo(TenantA, InstallationId)
        );
        var mediator = Substitute.For<ISender>();
        mediator
            .Send(Arg.Any<GetPluginContextQuery>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                handler.Handle(ci.Arg<GetPluginContextQuery>(), ci.Arg<CancellationToken>())
            );
        var controller = new PluginContextController(mediator);

        var tenantRes = await controller.GetTenantContext(CancellationToken.None);
        var userRes = await controller.GetUserContext(CancellationToken.None);
        var featuresRes = await controller.GetFeatures(CancellationToken.None);

        tenantRes.Should().BeOfType<OkObjectResult>();
        userRes.Should().BeOfType<OkObjectResult>();
        featuresRes.Should().BeOfType<OkObjectResult>();
    }
}
