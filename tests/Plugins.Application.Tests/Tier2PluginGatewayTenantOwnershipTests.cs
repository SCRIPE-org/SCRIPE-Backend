using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Plugins;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Plugins.Domain.Entities;
using Plugins.Domain.Interfaces;
using Plugins.Infrastructure.PluginHost;
using Xunit;

namespace Plugins.Application.Tests;

/// <summary>
/// Tier2PluginGateway.ForwardAsync previously relied entirely on the ambient EF tenant
/// query filter to keep a cross-tenant `installationId` from resolving -- Repository&lt;&gt;
/// .GetByIdAsync queries the plain DbSet (no IgnoreQueryFilters()), so in a real HTTP
/// request this is genuinely not exploitable today: BaseDbContext.CurrentTenantId reads
/// ICurrentUser.TenantId, which is provably identical (via the same ContextTenantId
/// fallback logic) to the calling controller's own ICurrentUser.EffectiveTenantId within
/// that request. But that protection was entirely implicit to this method -- nothing here
/// would have caught a future caching layer, a queued retry, or any other code path that
/// builds PluginsDbContext without a live per-request ICurrentUser.
///
/// These tests exercise the explicit defense-in-depth check added directly in
/// Tier2PluginGateway.ForwardAsync, independent of whichever repository/EF-filter
/// implementation is behind IPluginInstallationRepository in production.
/// </summary>
public sealed class Tier2PluginGatewayTenantOwnershipTests
{
    private readonly IPluginInstallationRepository _installationRepo =
        Substitute.For<IPluginInstallationRepository>();
    private readonly IPluginExecutionLogRepository _logRepo =
        Substitute.For<IPluginExecutionLogRepository>();
    private readonly IHttpClientFactory _httpClientFactory = Substitute.For<IHttpClientFactory>();

    public Tier2PluginGatewayTenantOwnershipTests()
    {
        // LogExecutionAsync's AddAsync returns Task<PluginExecutionLog>; stub it explicitly
        // rather than relying on NSubstitute's default-task behavior for a generic Task<T>.
        _logRepo
            .AddAsync(Arg.Any<PluginExecutionLog>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => callInfo.Arg<PluginExecutionLog>());
    }

    private static PluginSandbox MakeUnlimitedSandbox(
        IPluginInstallationRepository installationRepo
    )
    {
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .GetLimitAsync(
                Arg.Any<Guid>(),
                "Plugins.MaxApiCallsPerMinute",
                Arg.Any<CancellationToken>()
            )
            .Returns(-1); // unlimited, so rate limiting never interferes with these tests

        return new PluginSandbox(
            installationRepo,
            featureChecker,
            Substitute.For<ICacheService>(),
            Substitute.For<ILogger<PluginSandbox>>()
        );
    }

    private Tier2PluginGateway CreateGateway() =>
        new(
            _installationRepo,
            _logRepo,
            _httpClientFactory,
            MakeUnlimitedSandbox(_installationRepo),
            Substitute.For<ILogger<Tier2PluginGateway>>()
        );

    [Fact]
    public async Task ForwardAsync_ShouldReturn404_AndNeverTouchHttpClient_WhenInstallationBelongsToAnotherTenant()
    {
        var installationId = Guid.NewGuid();
        var ownerTenantId = Guid.NewGuid();
        var callerTenantId = Guid.NewGuid(); // different tenant making the request

        _installationRepo
            .GetByIdAsync(installationId, Arg.Any<CancellationToken>())
            .Returns(
                new PluginInstallation
                {
                    Id = installationId,
                    TenantId = ownerTenantId,
                    PluginDefinition = new Plugins.Domain.Entities.PluginDefinition
                    {
                        Id = Guid.NewGuid(),
                        BaseUrl = "https://plugin.example.com",
                    },
                }
            );

        var gateway = CreateGateway();
        var request = new PluginApiRequest(
            installationId,
            callerTenantId,
            "GET",
            "some/path",
            null,
            null
        );

        var response = await gateway.ForwardAsync(request, CancellationToken.None);

        response.StatusCode.Should().Be(404);
        response.IsSuccess.Should().BeFalse();
        response.ErrorMessage.Should().Be("Installation not found");
        _httpClientFactory.DidNotReceiveWithAnyArgs().CreateClient(default!);
    }

    [Fact]
    public async Task ForwardAsync_ShouldReturn404_WhenInstallationDoesNotExistAtAll()
    {
        var installationId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();

        _installationRepo
            .GetByIdAsync(installationId, Arg.Any<CancellationToken>())
            .Returns((PluginInstallation?)null);

        var gateway = CreateGateway();
        var request = new PluginApiRequest(
            installationId,
            tenantId,
            "GET",
            "some/path",
            null,
            null
        );

        var response = await gateway.ForwardAsync(request, CancellationToken.None);

        response.StatusCode.Should().Be(404);
        _httpClientFactory.DidNotReceiveWithAnyArgs().CreateClient(default!);
    }

    [Fact]
    public async Task ForwardAsync_ShouldPassTenantCheck_AndReachUrlValidation_WhenTenantMatches()
    {
        // Proves the new tenant-ownership check does not block a legitimate same-tenant
        // request: BaseUrl is deliberately non-HTTPS so BuildValidatedTargetUriAsync fails
        // deterministically at the "must use HTTPS" step (no DNS/network I/O), which is
        // only reachable once the tenant-ownership check above it has already passed.
        var installationId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();

        _installationRepo
            .GetByIdAsync(installationId, Arg.Any<CancellationToken>())
            .Returns(
                new PluginInstallation
                {
                    Id = installationId,
                    TenantId = tenantId,
                    Status = Plugins.Domain.Enums.InstallationStatus.Active,
                    PermissionGrants =
                    [
                        new PluginPermissionGrant
                        {
                            Id = Guid.NewGuid(),
                            PluginInstallationId = installationId,
                            TenantId = tenantId,
                            Permission = Plugins
                                .Application
                                .Abstractions
                                .PluginRuntimePermissions
                                .GatewayInvoke,
                            GrantedByUserId = Guid.NewGuid(),
                        },
                    ],
                    PluginDefinition = new Plugins.Domain.Entities.PluginDefinition
                    {
                        Id = Guid.NewGuid(),
                        BaseUrl = "http://plugin.example.com", // not https
                    },
                }
            );

        var gateway = CreateGateway();
        var request = new PluginApiRequest(
            installationId,
            tenantId,
            "GET",
            "some/path",
            null,
            null
        );

        var response = await gateway.ForwardAsync(request, CancellationToken.None);

        response.StatusCode.Should().Be(400);
        response.ErrorMessage.Should().Be("Plugin BaseUrl must use HTTPS");
    }
}
