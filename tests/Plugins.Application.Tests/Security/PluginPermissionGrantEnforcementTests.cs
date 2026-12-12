using System.IdentityModel.Tokens.Jwt;
using API.Controllers.Plugins;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Plugins;
using Core.Application.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Plugins.Application.Abstractions;
using Plugins.Application.Commands.Auth.ExchangePluginToken;
using Plugins.Application.Commands.PluginDataStore;
using Plugins.Application.DTOs;
using Plugins.Application.Queries;
using Plugins.Application.Queries.GetPluginContext;
using Plugins.Domain.Entities;
using Plugins.Domain.Enums;
using Plugins.Domain.Interfaces;
using Plugins.Infrastructure.PluginHost;
using Plugins.Infrastructure.Services;

namespace Plugins.Application.Tests.Security;

/// <summary>
/// Proves runtime <see cref="PluginPermissionGrant"/> enforcement across token exchange,
/// data store, webhook subscriptions, context endpoints, and Tier 2 plugin gateway calls.
/// </summary>
public sealed class PluginPermissionGrantEnforcementTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _installationId = Guid.NewGuid();
    private readonly Guid _pluginDefId = Guid.NewGuid();

    private PluginInstallation CreateActiveInstallation(
        string manifestJson = "{}",
        params string[] grantedPermissions
    ) =>
        new()
        {
            Id = _installationId,
            TenantId = _tenantId,
            PluginDefinitionId = _pluginDefId,
            Status = InstallationStatus.Active,
            PluginDefinition = new PluginDefinition
            {
                Id = _pluginDefId,
                Key = "scripe.test-plugin",
                BaseUrl = "http://plugin.example.com",
                ManifestJson = manifestJson,
            },
            PermissionGrants = grantedPermissions
                .Select(p => new PluginPermissionGrant
                {
                    Id = Guid.NewGuid(),
                    PluginInstallationId = _installationId,
                    TenantId = _tenantId,
                    Permission = p,
                    GrantedByUserId = Guid.NewGuid(),
                })
                .ToList(),
        };

    private static ICurrentUser CreatePluginCaller(
        Guid tenantId,
        Guid installationId,
        bool isPluginToken = true
    )
    {
        var user = Substitute.For<ICurrentUser>();
        user.IsAuthenticated.Returns(true);
        user.Id.Returns(installationId);
        user.Username.Returns("plugin-runner");
        user.TenantId.Returns(tenantId);
        user.ContextTenantId.Returns(tenantId);
        user.EffectiveTenantId.Returns(tenantId);
        if (isPluginToken)
        {
            user.GetClaim("plugin_token").Returns("true");
            user.GetClaim("scope").Returns("plugin-api");
            user.GetClaim("installation_id").Returns(installationId.ToString());
        }
        return user;
    }

    [Fact]
    public async Task ExchangePluginToken_EmbedsActivePermissionGrantsIntoIssuedJwt()
    {
        var apiKeyRepo = Substitute.For<IPluginApiKeyRepository>();
        var uow = Substitute.For<IPluginsUnitOfWork>();
        var installation = CreateActiveInstallation(
            "{}",
            PluginRuntimePermissions.DataStoreRead,
            PluginRuntimePermissions.WebhooksSubscribe
        );

        apiKeyRepo
            .GetActiveByHashAsync(Arg.Any<string>(), _installationId, Arg.Any<CancellationToken>())
            .Returns(
                new PluginApiKey
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    PluginInstallationId = _installationId,
                    IsActive = true,
                    PluginInstallation = installation,
                }
            );

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Jwt:Secret"] = "super_secret_32_byte_minimum_test_key_1234",
                    ["Jwt:Issuer"] = "SCRIPE",
                    ["Jwt:Audience"] = "SCRIPE",
                }
            )
            .Build();
        var tokenService = new PluginTokenService(config);

        var handler = new ExchangePluginTokenCommandHandler(apiKeyRepo, tokenService, uow);
        var result = await handler.Handle(
            new ExchangePluginTokenCommand("pk_live_test_secret", _installationId),
            CancellationToken.None
        );

        Assert.True(result.IsSuccess);
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(result.Value.AccessToken);
        var permissionClaims = jwt
            .Claims.Where(c => c.Type == "plugin_permission")
            .Select(c => c.Value)
            .ToList();

        Assert.Contains(PluginRuntimePermissions.DataStoreRead, permissionClaims);
        Assert.Contains(PluginRuntimePermissions.WebhooksSubscribe, permissionClaims);
    }

    [Fact]
    public async Task PluginDataStoreHandlers_WithoutMatchingGrant_ReturnForbidden()
    {
        var installationRepo = Substitute.For<IPluginInstallationRepository>();
        var dataStoreRepo = Substitute.For<IPluginDataStoreRepository>();
        var uow = Substitute.For<IPluginsUnitOfWork>();
        var featureChecker = Substitute.For<IFeatureChecker>();
        var idEncryption = Substitute.For<IIdEncryptionService>();

        // Only ContextRead granted -- lacks data_store.read and data_store.write
        installationRepo
            .GetByIdAsync(_installationId, Arg.Any<CancellationToken>())
            .Returns(CreateActiveInstallation("{}", PluginRuntimePermissions.ContextRead));

        var getHandler = new GetPluginDataStoreQueryHandler(
            installationRepo,
            dataStoreRepo,
            idEncryption
        );
        var getRes = await getHandler.Handle(
            new GetPluginDataStoreQuery(_installationId, _tenantId, "ns", 1, 50, _installationId),
            CancellationToken.None
        );
        Assert.False(getRes.IsSuccess);
        Assert.Equal(ErrorType.Forbidden, getRes.Error.Type);

        var setHandler = new SetPluginDataCommandHandler(
            installationRepo,
            dataStoreRepo,
            featureChecker,
            uow
        );
        var setRes = await setHandler.Handle(
            new SetPluginDataCommand(_installationId, _tenantId, "ns", "k", "{}", _installationId),
            CancellationToken.None
        );
        Assert.False(setRes.IsSuccess);
        Assert.Equal(ErrorType.Forbidden, setRes.Error.Type);

        var deleteHandler = new DeletePluginDataCommandHandler(
            installationRepo,
            dataStoreRepo,
            uow
        );
        var delRes = await deleteHandler.Handle(
            new DeletePluginDataCommand(_installationId, _tenantId, "ns", "k", _installationId),
            CancellationToken.None
        );
        Assert.False(delRes.IsSuccess);
        Assert.Equal(ErrorType.Forbidden, delRes.Error.Type);
        await dataStoreRepo
            .DidNotReceiveWithAnyArgs()
            .DeleteAsync(default, default!, default!, default);
    }

    [Fact]
    public async Task PluginWebhookHandlers_WithoutWebhooksSubscribeGrant_ReturnForbidden()
    {
        var installationRepo = Substitute.For<IPluginInstallationRepository>();
        var subscriptionRepo = Substitute.For<IPluginWebhookSubscriptionRepository>();
        var uow = Substitute.For<IPluginsUnitOfWork>();
        var subscriptionId = Guid.NewGuid();

        installationRepo
            .GetByIdAsync(_installationId, Arg.Any<CancellationToken>())
            .Returns(CreateActiveInstallation("{}", PluginRuntimePermissions.DataStoreRead));
        subscriptionRepo
            .GetByIdAsync(subscriptionId, Arg.Any<CancellationToken>())
            .Returns(
                new PluginWebhookSubscription
                {
                    Id = subscriptionId,
                    PluginInstallationId = _installationId,
                    TenantId = _tenantId,
                    EventType = "booking.created",
                    CallbackUrl = "https://example.com/hook",
                }
            );

        var subHandler = new SubscribePluginWebhookCommandHandler(
            installationRepo,
            subscriptionRepo,
            uow
        );
        var subRes = await subHandler.Handle(
            new SubscribePluginWebhookCommand(
                _installationId,
                _tenantId,
                "booking.created",
                "https://example.com/hook",
                _installationId
            ),
            CancellationToken.None
        );
        Assert.False(subRes.IsSuccess);
        Assert.Equal(ErrorType.Forbidden, subRes.Error.Type);

        var unsubHandler = new UnsubscribePluginWebhookCommandHandler(
            subscriptionRepo,
            installationRepo,
            uow
        );
        var unsubRes = await unsubHandler.Handle(
            new UnsubscribePluginWebhookCommand(subscriptionId, _tenantId, _installationId),
            CancellationToken.None
        );
        Assert.False(unsubRes.IsSuccess);
        Assert.Equal(ErrorType.Forbidden, unsubRes.Error.Type);
        subscriptionRepo.DidNotReceiveWithAnyArgs().Delete(default!);
    }

    [Fact]
    public async Task PluginContextController_WithoutContextReadGrantOrPluginToken_Returns403()
    {
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(_tenantId, "Plugins.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);
        var installationRepo = Substitute.For<IPluginInstallationRepository>();
        installationRepo
            .GetByIdAsync(_installationId, Arg.Any<CancellationToken>())
            .Returns(CreateActiveInstallation("{}", PluginRuntimePermissions.DataStoreRead));

        // 1. Plugin token without context.read grant -> 403
        var pluginCaller = CreatePluginCaller(_tenantId, _installationId, isPluginToken: true);
        var handlerMissingGrant = new GetPluginContextQueryHandler(
            pluginCaller,
            featureChecker,
            installationRepo
        );
        var mediatorMissingGrant = Substitute.For<ISender>();
        mediatorMissingGrant
            .Send(Arg.Any<GetPluginContextQuery>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                handlerMissingGrant.Handle(
                    ci.Arg<GetPluginContextQuery>(),
                    ci.Arg<CancellationToken>()
                )
            );
        var controllerMissingGrant = new PluginContextController(mediatorMissingGrant);
        var missingGrantResult =
            await controllerMissingGrant.GetTenantContext(CancellationToken.None) as ObjectResult;
        Assert.NotNull(missingGrantResult);
        Assert.Equal(StatusCodes.Status403Forbidden, missingGrantResult!.StatusCode);

        // 2. Non-plugin user token even if installation has context.read -> 403
        installationRepo
            .GetByIdAsync(_installationId, Arg.Any<CancellationToken>())
            .Returns(CreateActiveInstallation("{}", PluginRuntimePermissions.ContextRead));
        var regularUserCaller = CreatePluginCaller(
            _tenantId,
            _installationId,
            isPluginToken: false
        );
        var handlerRegularUser = new GetPluginContextQueryHandler(
            regularUserCaller,
            featureChecker,
            installationRepo
        );
        var mediatorRegularUser = Substitute.For<ISender>();
        mediatorRegularUser
            .Send(Arg.Any<GetPluginContextQuery>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                handlerRegularUser.Handle(
                    ci.Arg<GetPluginContextQuery>(),
                    ci.Arg<CancellationToken>()
                )
            );
        var controllerRegularUser = new PluginContextController(mediatorRegularUser);
        var regularUserResult =
            await controllerRegularUser.GetFeatures(CancellationToken.None) as ObjectResult;
        Assert.NotNull(regularUserResult);
        Assert.Equal(StatusCodes.Status403Forbidden, regularUserResult!.StatusCode);
    }

    [Fact]
    public async Task Tier2PluginGateway_WithoutDeclaredOrAnyPermissionGrant_Returns403_AndNeverCallsHttpClient()
    {
        var installationRepo = Substitute.For<IPluginInstallationRepository>();
        var logRepo = Substitute.For<IPluginExecutionLogRepository>();
        logRepo
            .AddAsync(Arg.Any<PluginExecutionLog>(), Arg.Any<CancellationToken>())
            .Returns(ci => ci.Arg<PluginExecutionLog>());
        var httpClientFactory = Substitute.For<IHttpClientFactory>();
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .GetLimitAsync(_tenantId, "Plugins.MaxApiCallsPerMinute", Arg.Any<CancellationToken>())
            .Returns(-1);

        var sandbox = new PluginSandbox(
            installationRepo,
            featureChecker,
            Substitute.For<ICacheService>(),
            Substitute.For<ILogger<PluginSandbox>>()
        );
        var gateway = new Tier2PluginGateway(
            installationRepo,
            logRepo,
            httpClientFactory,
            sandbox,
            Substitute.For<ILogger<Tier2PluginGateway>>()
        );

        // Case A: Manifest declares tactics.read + venue.read, only tactics.read is granted -> 403
        installationRepo
            .GetByIdAsync(_installationId, Arg.Any<CancellationToken>())
            .Returns(
                CreateActiveInstallation(
                    "{\"permissions\":[\"tactics.read\",\"venue.read\"]}",
                    "tactics.read"
                )
            );

        var missingDeclaredResp = await gateway.ForwardAsync(
            new PluginApiRequest(_installationId, _tenantId, "tactics", "GET", null, null),
            CancellationToken.None
        );
        Assert.Equal(403, missingDeclaredResp.StatusCode);
        Assert.False(missingDeclaredResp.IsSuccess);
        httpClientFactory.DidNotReceiveWithAnyArgs().CreateClient(default!);

        // Case B: No grants at all -> 403
        installationRepo
            .GetByIdAsync(_installationId, Arg.Any<CancellationToken>())
            .Returns(CreateActiveInstallation("{}"));

        var noGrantsResp = await gateway.ForwardAsync(
            new PluginApiRequest(_installationId, _tenantId, "tactics", "GET", null, null),
            CancellationToken.None
        );
        Assert.Equal(403, noGrantsResp.StatusCode);
        Assert.False(noGrantsResp.IsSuccess);
        httpClientFactory.DidNotReceiveWithAnyArgs().CreateClient(default!);
    }

    [Fact]
    public async Task Tier2PluginGateway_WithMalformedManifestOrUnrelatedNonGatewayGrant_Returns403_AndNeverCallsHttpClient()
    {
        var installationRepo = Substitute.For<IPluginInstallationRepository>();
        var logRepo = Substitute.For<IPluginExecutionLogRepository>();
        logRepo
            .AddAsync(Arg.Any<PluginExecutionLog>(), Arg.Any<CancellationToken>())
            .Returns(ci => ci.Arg<PluginExecutionLog>());
        var httpClientFactory = Substitute.For<IHttpClientFactory>();
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .GetLimitAsync(_tenantId, "Plugins.MaxApiCallsPerMinute", Arg.Any<CancellationToken>())
            .Returns(-1);

        var sandbox = new PluginSandbox(
            installationRepo,
            featureChecker,
            Substitute.For<ICacheService>(),
            Substitute.For<ILogger<PluginSandbox>>()
        );
        var gateway = new Tier2PluginGateway(
            installationRepo,
            logRepo,
            httpClientFactory,
            sandbox,
            Substitute.For<ILogger<Tier2PluginGateway>>()
        );

        // Case C: Malformed ManifestJson fails closed even when installation holds grants -> 403
        installationRepo
            .GetByIdAsync(_installationId, Arg.Any<CancellationToken>())
            .Returns(
                CreateActiveInstallation(
                    "{not-valid-json",
                    PluginRuntimePermissions.GatewayInvoke,
                    PluginRuntimePermissions.ContextRead
                )
            );

        var malformedResp = await gateway.ForwardAsync(
            new PluginApiRequest(_installationId, _tenantId, "tactics", "GET", null, null),
            CancellationToken.None
        );
        Assert.Equal(403, malformedResp.StatusCode);
        Assert.False(malformedResp.IsSuccess);
        httpClientFactory.DidNotReceiveWithAnyArgs().CreateClient(default!);

        // Case D: Valid manifest omits permissions, installation holds only unrelated context.read (no gateway.invoke) -> 403
        installationRepo
            .GetByIdAsync(_installationId, Arg.Any<CancellationToken>())
            .Returns(CreateActiveInstallation("{}", PluginRuntimePermissions.ContextRead));

        var unrelatedGrantResp = await gateway.ForwardAsync(
            new PluginApiRequest(_installationId, _tenantId, "tactics", "GET", null, null),
            CancellationToken.None
        );
        Assert.Equal(403, unrelatedGrantResp.StatusCode);
        Assert.False(unrelatedGrantResp.IsSuccess);
        httpClientFactory.DidNotReceiveWithAnyArgs().CreateClient(default!);
    }

    [Fact]
    public async Task PluginDataStoreController_WhenCallerIsNotPluginToken_Returns403()
    {
        var mediator = Substitute.For<AstraFlow.Mediator.ISender>();
        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt("enc-inst").Returns(_installationId);

        var nonPluginCaller = CreatePluginCaller(_tenantId, _installationId, isPluginToken: false);
        var controller = new PluginDataStoreController(mediator, nonPluginCaller, idEncryption)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

        var res =
            await controller.List("enc-inst", "default", 1, 50, CancellationToken.None)
            as ObjectResult;
        Assert.NotNull(res);
        Assert.Equal(StatusCodes.Status403Forbidden, res!.StatusCode);
        await mediator.DidNotReceiveWithAnyArgs().Send(default!, default);
    }

    [Fact]
    public async Task PluginWebhookController_WhenCallerIsNotPluginToken_Returns403()
    {
        var mediator = Substitute.For<AstraFlow.Mediator.ISender>();
        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt("enc-inst").Returns(_installationId);

        var nonPluginCaller = CreatePluginCaller(_tenantId, _installationId, isPluginToken: false);
        var controller = new PluginWebhookController(mediator, nonPluginCaller, idEncryption)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

        var res =
            await controller.Subscribe(
                new SubscribeWebhookRequest(
                    "enc-inst",
                    "booking.created",
                    "https://example.com/hook"
                ),
                CancellationToken.None
            ) as ObjectResult;
        Assert.NotNull(res);
        Assert.Equal(StatusCodes.Status403Forbidden, res!.StatusCode);
        await mediator.DidNotReceiveWithAnyArgs().Send(default!, default);
    }
}
