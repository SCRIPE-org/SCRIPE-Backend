using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using API.Controllers;
using API.Filters;
using API.Middleware;
using API.Security;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Database;
using Core.Infrastructure.Services;
using Identity.Application.Abstractions;
using Integrations.Application.Abstractions;
using Integrations.Application.Queries;
using Integrations.Domain.Entities;
using Integrations.Infrastructure.BackgroundJobs;
using Integrations.Infrastructure.Persistence;
using Integrations.Infrastructure.Persistence.Repositories;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace API.UnitTests.Security;

/// <summary>
/// Verifies runtime enforcement of persisted API key <see cref="ApiKeyEnvironment"/>,
/// strict host environment resolution, <c>AllowedOrigins</c> defense-in-depth,
/// steward-only <c>OwnerUserId</c> anti-escalation, insights FLS parity, strict query parsing,
/// and live <c>NotifyOnExpiry</c>/<c>NotifyOnUnusualActivity</c> background alerts (SCRIPE-897).
/// </summary>
public sealed class ApiKeyFlagshipEnforcementTests
{
    private sealed class FixedTimeProvider(DateTime utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() =>
            new(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc));
    }

    [Theory]
    [InlineData("GET", "dashboard-summary")]
    [InlineData("GET", "owner-options")]
    [InlineData("GET", "{id}/insights")]
    public void InsightsEndpointsResolveBothIntegrationsAndApiKeysFlsResources(
        string verb,
        string path
    )
    {
        var controllerType = typeof(ApiKeyInsightsController);
        var action = Assert.Single(
            controllerType.GetMethods(),
            m =>
                m.GetCustomAttributes<HttpMethodAttribute>()
                    .Any(r => r.Template == path && r.HttpMethods.Contains(verb))
        );

        var metadata = new List<object>();
        metadata.AddRange(controllerType.GetCustomAttributes(inherit: true));
        metadata.AddRange(action.GetCustomAttributes(inherit: true));

        var httpContext = new DefaultHttpContext();
        httpContext.SetEndpoint(
            new Endpoint(_ => Task.CompletedTask, new EndpointMetadataCollection(metadata), path)
        );

        var resolved = EndpointResourceResolver.ResolveAll(httpContext);
        Assert.Contains("integrations", resolved);
        Assert.Contains("apikeys", resolved);
    }

    [Fact]
    public async Task OwnerOptionsRequiresCreateOrUpdatePermissionAndOmitsEmail()
    {
        var tenantId = Guid.NewGuid();
        var sender = Substitute.For<ISender>();
        var readOnlyUser = Substitute.For<ICurrentUser>();
        readOnlyUser.TenantId.Returns(tenantId);
        readOnlyUser.HasPermission("apikeys.create").Returns(false);
        readOnlyUser.HasPermission("apikeys.update").Returns(false);

        var deniedController = new ApiKeyInsightsController(sender, readOnlyUser);
        var denied = await deniedController.GetOwnerOptions();
        var deniedObj = Assert.IsType<ObjectResult>(denied);
        Assert.Equal(StatusCodes.Status403Forbidden, deniedObj.StatusCode);
        await sender.DidNotReceive()
            .Send(Arg.Any<GetApiKeyOwnerOptionsQuery>(), Arg.Any<CancellationToken>());

        var editorUser = Substitute.For<ICurrentUser>();
        editorUser.TenantId.Returns(tenantId);
        editorUser.HasPermission("apikeys.update").Returns(true);
        sender.Send(Arg.Any<GetApiKeyOwnerOptionsQuery>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success<IReadOnlyList<Integrations.Application.DTOs.ApiKeyOwnerOptionDto>>(
                    [new("enc:1", "ahly.admin", "AA")]
                )
            );
        var allowedController = new ApiKeyInsightsController(sender, editorUser);
        var allowed = await allowedController.GetOwnerOptions(search: "ahly", take: 250);
        Assert.IsType<OkObjectResult>(allowed);
        Assert.Null(typeof(Integrations.Application.DTOs.ApiKeyOwnerOptionDto).GetProperty("Email"));

        var userReader = Substitute.For<IUserReader>();
        var idEnc = Substitute.For<IIdEncryptionService>();
        idEnc.Encrypt(Arg.Any<Guid>()).Returns(c => $"enc:{c.Arg<Guid>():D}");
        var memberId = Guid.NewGuid();
        var foreignId = Guid.NewGuid();
        userReader
            .GetUsersWithPermissionAsync(tenantId, "apikeys.view", null, Arg.Any<CancellationToken>())
            .Returns(
                [
                    new UserSummary(memberId, tenantId, "ahly.admin", "hidden@club.eg"),
                    new UserSummary(foreignId, Guid.NewGuid(), "other.tenant", "other@evil.eg"),
                ]
            );
        var handler = new GetApiKeyOwnerOptionsQueryHandler(userReader, idEnc);
        var queryResult = await handler.Handle(
            new GetApiKeyOwnerOptionsQuery(tenantId, Search: "ahly", Take: 999),
            CancellationToken.None
        );
        Assert.True(queryResult.IsSuccess);
        var single = Assert.Single(queryResult.Value);
        Assert.Equal($"enc:{memberId:D}", single.UserId);
        Assert.Equal("ahly.admin", single.DisplayName);
        Assert.Equal("AA", single.Initials);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("99")]
    [InlineData("qa")]
    [InlineData("")]
    public async Task DashboardSummaryRejectsInvalidOrNumericEnvironmentQueryParam(string rawEnv)
    {
        var sender = Substitute.For<ISender>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(Guid.NewGuid());
        var controller = new ApiKeyInsightsController(sender, currentUser);

        var result = await controller.GetDashboardSummary(days: 30, environment: rawEnv);

        var obj = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status422UnprocessableEntity, obj.StatusCode);
        await sender.DidNotReceive()
            .Send(Arg.Any<GetApiKeyDashboardSummaryQuery>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public void HostEnvironmentResolverEnforcesProductionAndRejectsInvalidConfig()
    {
        var prodHost = Substitute.For<IHostEnvironment>();
        prodHost.EnvironmentName.Returns(Environments.Production);
        var prodResolver = new ApiKeyHostEnvironmentResolver(
            prodHost,
            Options.Create(new ApiKeyRuntimeOptions { HostEnvironment = "Development" })
        );
        var prodResult = prodResolver.Resolve();
        Assert.True(prodResult.IsValid);
        Assert.Equal(ApiKeyEnvironment.Production, prodResult.Environment);

        var devHost = Substitute.For<IHostEnvironment>();
        devHost.EnvironmentName.Returns(Environments.Development);
        foreach (var bad in new[] { "0", "99", "sandbox" })
        {
            var res = new ApiKeyHostEnvironmentResolver(
                devHost,
                Options.Create(new ApiKeyRuntimeOptions { HostEnvironment = bad })
            ).Resolve();
            Assert.False(res.IsValid);
        }

        var qaHost = Substitute.For<IHostEnvironment>();
        qaHost.EnvironmentName.Returns("QA");
        Assert.False(new ApiKeyHostEnvironmentResolver(qaHost).Resolve().IsValid);

        var noHost = new ApiKeyHostEnvironmentResolver(null).Resolve();
        Assert.True(noHost.IsValid);
        Assert.Equal(ApiKeyEnvironment.Production, noHost.Environment);
    }

    [Theory]
    [InlineData(ApiKeyEnvironment.Production, "Production", "sc_live_", true)]
    [InlineData(ApiKeyEnvironment.Staging, "Staging", "sc_stage_", true)]
    [InlineData(ApiKeyEnvironment.Development, "Development", "sc_dev_", true)]
    [InlineData(ApiKeyEnvironment.Production, "Staging", "sc_live_", false)]
    [InlineData(ApiKeyEnvironment.Production, "Development", "sc_live_", false)]
    [InlineData(ApiKeyEnvironment.Staging, "Production", "sc_live_", false)] // forged sc_live_ prefix!
    [InlineData(ApiKeyEnvironment.Staging, "Development", "sc_stage_", false)]
    [InlineData(ApiKeyEnvironment.Development, "Production", "sc_live_", false)]
    [InlineData(ApiKeyEnvironment.Development, "Staging", "sc_dev_", false)]
    public async Task MiddlewareEnforcesPersistedEnvironmentMatrixAndIgnoresForgedPrefix(
        ApiKeyEnvironment persistedEnv,
        string hostEnvName,
        string wirePrefix,
        bool shouldAllow
    )
    {
        var tenantId = Guid.NewGuid();
        var creatorId = Guid.NewGuid();
        var rawSecret = $"{wirePrefix}secret_{Guid.NewGuid():N}";
        var hostEnv = Substitute.For<IHostEnvironment>();
        hostEnv.EnvironmentName.Returns(hostEnvName);

        var authority = Substitute.For<ICreatorSecurityAuthorityResolver>();
        authority
            .ResolveForApiKeyAsync(tenantId, creatorId, Arg.Any<CancellationToken>())
            .Returns(
                new CreatorAuthorityResult(
                    CreatorAuthorityStatus.Authorized,
                    ["OPERATOR"],
                    ["apikeys.view"],
                    new Dictionary<string, List<string>>(),
                    new Dictionary<string, string>(),
                    []
                )
            );

        var (provider, _) = await SeedMiddlewareHostAsync(
            tenantId,
            creatorId,
            rawSecret,
            persistedEnv,
            allowedOrigins: null,
            ownerUserId: creatorId,
            hostEnv,
            authority
        );
        await using var _ = provider;
        await using var scope = provider.CreateAsyncScope();

        var ctx = BuildRequest(scope.ServiceProvider, rawSecret, origin: null);
        var reached = false;
        var middleware = new ApiKeyUsageMiddleware(
            _ =>
            {
                reached = true;
                return Task.CompletedTask;
            },
            provider
        );

        await middleware.InvokeAsync(ctx);

        Assert.Equal(shouldAllow, reached);
        if (!shouldAllow)
        {
            Assert.Equal(StatusCodes.Status403Forbidden, ctx.Response.StatusCode);
            Assert.Equal("no-store", ctx.Response.Headers.CacheControl.ToString());
            ctx.Response.Body.Position = 0;
            using var doc = await JsonDocument.ParseAsync(ctx.Response.Body);
            Assert.Equal("ENVIRONMENT_MISMATCH", doc.RootElement.GetProperty("error").GetString());
        }
    }

    [Theory]
    [InlineData("https://app.club.eg", "https://app.club.eg", true)]
    [InlineData("https://app.club.eg", null, false)]
    [InlineData("https://app.club.eg", "https://evil.club.eg", false)]
    [InlineData("https://app.club.eg", "null", false)]
    [InlineData("https://app.club.eg", "https://*.club.eg", false)]
    [InlineData(null, null, true)]
    public async Task MiddlewareEnforcesStrictAllowedOrigins(
        string? allowedOrigins,
        string? requestOrigin,
        bool shouldAllow
    )
    {
        var tenantId = Guid.NewGuid();
        var creatorId = Guid.NewGuid();
        var rawSecret = $"sc_live_{Guid.NewGuid():N}";
        var hostEnv = Substitute.For<IHostEnvironment>();
        hostEnv.EnvironmentName.Returns(Environments.Production);
        var authority = Substitute.For<ICreatorSecurityAuthorityResolver>();
        authority
            .ResolveForApiKeyAsync(tenantId, creatorId, Arg.Any<CancellationToken>())
            .Returns(
                new CreatorAuthorityResult(
                    CreatorAuthorityStatus.Authorized,
                    ["OPERATOR"],
                    ["apikeys.view"],
                    new Dictionary<string, List<string>>(),
                    new Dictionary<string, string>(),
                    []
                )
            );

        var (provider, _) = await SeedMiddlewareHostAsync(
            tenantId,
            creatorId,
            rawSecret,
            ApiKeyEnvironment.Production,
            allowedOrigins,
            ownerUserId: creatorId,
            hostEnv,
            authority
        );
        await using var _ = provider;
        await using var scope = provider.CreateAsyncScope();

        var ctx = BuildRequest(scope.ServiceProvider, rawSecret, requestOrigin);
        var reached = false;
        var middleware = new ApiKeyUsageMiddleware(
            _ =>
            {
                reached = true;
                return Task.CompletedTask;
            },
            provider
        );

        await middleware.InvokeAsync(ctx);

        Assert.Equal(shouldAllow, reached);
        if (!shouldAllow)
        {
            Assert.Equal(StatusCodes.Status403Forbidden, ctx.Response.StatusCode);
            Assert.Equal("no-store", ctx.Response.Headers.CacheControl.ToString());
            ctx.Response.Body.Position = 0;
            using var doc = await JsonDocument.ParseAsync(ctx.Response.Body);
            Assert.Equal("ORIGIN_NOT_ALLOWED", doc.RootElement.GetProperty("error").GetString());
        }
    }

    [Fact]
    public async Task MiddlewareRejectsDuplicateOriginHeadersWith403()
    {
        var tenantId = Guid.NewGuid();
        var creatorId = Guid.NewGuid();
        var rawSecret = $"sc_live_{Guid.NewGuid():N}";
        var hostEnv = Substitute.For<IHostEnvironment>();
        hostEnv.EnvironmentName.Returns(Environments.Production);
        var authority = Substitute.For<ICreatorSecurityAuthorityResolver>();
        authority
            .ResolveForApiKeyAsync(tenantId, creatorId, Arg.Any<CancellationToken>())
            .Returns(
                new CreatorAuthorityResult(
                    CreatorAuthorityStatus.Authorized,
                    ["OPERATOR"],
                    ["apikeys.view"],
                    new Dictionary<string, List<string>>(),
                    new Dictionary<string, string>(),
                    []
                )
            );

        var (provider, _) = await SeedMiddlewareHostAsync(
            tenantId,
            creatorId,
            rawSecret,
            ApiKeyEnvironment.Production,
            "https://app.club.eg",
            ownerUserId: creatorId,
            hostEnv,
            authority
        );
        await using var _ = provider;
        await using var scope = provider.CreateAsyncScope();

        var ctx = BuildRequest(scope.ServiceProvider, rawSecret, origin: null);
        ctx.Request.Headers.Origin = new Microsoft.Extensions.Primitives.StringValues(
            ["https://app.club.eg", "https://evil.club.eg"]
        );

        var reached = false;
        var middleware = new ApiKeyUsageMiddleware(
            _ =>
            {
                reached = true;
                return Task.CompletedTask;
            },
            provider
        );

        await middleware.InvokeAsync(ctx);
        Assert.False(reached);
        Assert.Equal(StatusCodes.Status403Forbidden, ctx.Response.StatusCode);
        Assert.Equal("no-store", ctx.Response.Headers.CacheControl.ToString());
    }

    [Fact]
    public async Task OwnerUserIdStewardNeverEscalatesRuntimeAuthorityBeyondCreatedBy()
    {
        var tenantId = Guid.NewGuid();
        var lowPrivilegeCreator = Guid.NewGuid();
        var tenantAdminOwner = Guid.NewGuid();
        var rawSecret = $"sc_live_{Guid.NewGuid():N}";
        var hostEnv = Substitute.For<IHostEnvironment>();
        hostEnv.EnvironmentName.Returns(Environments.Production);

        var authority = Substitute.For<ICreatorSecurityAuthorityResolver>();
        authority
            .ResolveForApiKeyAsync(tenantId, lowPrivilegeCreator, Arg.Any<CancellationToken>())
            .Returns(
                new CreatorAuthorityResult(
                    CreatorAuthorityStatus.Authorized,
                    ["VIEWER"],
                    ["apikeys.view"],
                    new Dictionary<string, List<string>>(),
                    new Dictionary<string, string>(),
                    []
                )
            );

        var (provider, _) = await SeedMiddlewareHostAsync(
            tenantId,
            lowPrivilegeCreator,
            rawSecret,
            ApiKeyEnvironment.Production,
            allowedOrigins: null,
            ownerUserId: tenantAdminOwner,
            hostEnv,
            authority,
            scopes: "apikeys.view,apikeys.delete,roles.manage_permissions"
        );
        await using var _ = provider;
        await using var scope = provider.CreateAsyncScope();

        var ctx = BuildRequest(scope.ServiceProvider, rawSecret, origin: null);
        ApiKeyEffectiveSecurityContext? effective = null;
        var middleware = new ApiKeyUsageMiddleware(
            c =>
            {
                effective = c.Items[ApiKeyRequestItemKeys.EffectiveSecurityContext]
                    as ApiKeyEffectiveSecurityContext;
                return Task.CompletedTask;
            },
            provider
        );

        await middleware.InvokeAsync(ctx);

        Assert.NotNull(effective);
        Assert.Contains("apikeys.view", effective!.Permissions);
        Assert.DoesNotContain("apikeys.delete", effective.Permissions);
        Assert.DoesNotContain("roles.manage_permissions", effective.Permissions);

        await authority
            .Received(1)
            .ResolveForApiKeyAsync(tenantId, lowPrivilegeCreator, Arg.Any<CancellationToken>());
        await authority
            .DidNotReceive()
            .ResolveForApiKeyAsync(tenantId, tenantAdminOwner, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task InsightsRepositoryQueriesUseAsNoTrackingAndEnforceTenantIsolation()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var keyA = Guid.NewGuid();
        var keyB = Guid.NewGuid();
        var options = new DbContextOptionsBuilder<SqlServerIntegrationsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        var actor = Substitute.For<ICurrentUser>();
        actor.TenantId.Returns(tenantA);

        await using var db = new SqlServerIntegrationsDbContext(options, new DatabaseOptions(), actor);
        db.ApiKeys.AddRange(
            new ApiKey
            {
                Id = keyA,
                TenantId = tenantA,
                Name = "Tenant A Key",
                Prefix = "aaaa1111",
                KeyHash = "hash-a",
                Scopes = "apikeys.view",
                Environment = ApiKeyEnvironment.Production,
            },
            new ApiKey
            {
                Id = keyB,
                TenantId = tenantB,
                Name = "Tenant B Key",
                Prefix = "bbbb2222",
                KeyHash = "hash-b",
                Scopes = "apikeys.view",
                Environment = ApiKeyEnvironment.Production,
            }
        );
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var repo = new ApiKeyInsightsRepository(db);
        var tenantAKeys = await repo.GetTenantKeysAsync(tenantA, ApiKeyEnvironment.Production);
        Assert.Single(tenantAKeys);
        Assert.Equal(keyA, tenantAKeys[0].Id);
        Assert.Empty(db.ChangeTracker.Entries());
        Assert.Null(await repo.GetKeyByIdAsync(tenantA, keyB));
    }

    [Fact]
    public async Task QuotaAlertJobEmitsDedupedExpiryAndUnusualActivityAlerts()
    {
        var now = new DateTime(2026, 12, 31, 12, 0, 0, DateTimeKind.Utc);
        var tenantId = Guid.NewGuid();
        var expiringKeyId = Guid.NewGuid();
        var noisyKeyId = Guid.NewGuid();
        var quietKeyId = Guid.NewGuid();
        var options = new DbContextOptionsBuilder<SqlServerIntegrationsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;

        await using var db = new SqlServerIntegrationsDbContext(options, new DatabaseOptions());
        db.ApiKeys.AddRange(
            new ApiKey
            {
                Id = expiringKeyId,
                TenantId = tenantId,
                Name = "Expiring",
                Prefix = "exp12345",
                KeyHash = "hash-exp",
                Scopes = "apikeys.view",
                ExpiresAt = now.AddDays(5),
                NotifyOnExpiry = true,
                NotifyOnUnusualActivity = false,
            },
            new ApiKey
            {
                Id = noisyKeyId,
                TenantId = tenantId,
                Name = "Noisy",
                Prefix = "nsy12345",
                KeyHash = "hash-nsy",
                Scopes = "apikeys.view",
                NotifyOnExpiry = false,
                NotifyOnUnusualActivity = true,
            },
            new ApiKey
            {
                Id = quietKeyId,
                TenantId = tenantId,
                Name = "OptOut",
                Prefix = "opt12345",
                KeyHash = "hash-opt",
                Scopes = "apikeys.view",
                NotifyOnExpiry = false,
                NotifyOnUnusualActivity = false,
            }
        );
        for (var i = 0; i < 20; i++)
        {
            db.ApiKeyUsageLogs.AddRange(
                new ApiKeyUsageLog
                {
                    Id = Guid.NewGuid(),
                    ApiKeyId = noisyKeyId,
                    TenantId = tenantId,
                    Endpoint = "/api/v1/test",
                    Method = "GET",
                    StatusCode = i < 8 ? 500 : 200,
                    ResponseTimeMs = 15,
                    RequestedAt = now.AddMinutes(-10),
                },
                new ApiKeyUsageLog
                {
                    Id = Guid.NewGuid(),
                    ApiKeyId = quietKeyId,
                    TenantId = tenantId,
                    Endpoint = "/api/v1/test",
                    Method = "GET",
                    StatusCode = 500,
                    ResponseTimeMs = 15,
                    RequestedAt = now.AddMinutes(-10),
                }
            );
        }
        await db.SaveChangesAsync();

        var cacheStore = new Dictionary<string, string>();
        var cache = Substitute.For<ICacheService>();
        cache
            .GetAsync<string>(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ci => cacheStore.TryGetValue(ci.Arg<string>(), out var v) ? v : null);
        cache
            .SetAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<TimeSpan?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
            {
                cacheStore[ci.ArgAt<string>(0)] = ci.ArgAt<string>(1);
                return Task.CompletedTask;
            });

        var job = new ApiKeyQuotaAlertJob(
            db,
            cache,
            new InMemoryApiKeyCounterStore(),
            NullLogger<ApiKeyQuotaAlertJob>.Instance,
            rlsElevation: null,
            clock: new FixedTimeProvider(now)
        );

        await job.ExecuteAsync();
        Assert.Contains($"alert:apikey:expiry:{expiringKeyId:D}:7d", cacheStore.Keys);
        Assert.Contains($"alert:apikey:anomaly:{noisyKeyId:D}", cacheStore.Keys);
        Assert.DoesNotContain($"alert:apikey:anomaly:{quietKeyId:D}", cacheStore.Keys);

        // Second run must deduplicate cleanly.
        await job.ExecuteAsync();
        await cache
            .Received(1)
            .SetAsync(
                $"alert:apikey:expiry:{expiringKeyId:D}:7d",
                "true",
                Arg.Any<TimeSpan?>(),
                Arg.Any<CancellationToken>()
            );
        await cache
            .Received(1)
            .SetAsync(
                $"alert:apikey:anomaly:{noisyKeyId:D}",
                "true",
                Arg.Any<TimeSpan?>(),
                Arg.Any<CancellationToken>()
            );
    }

    private static async Task<(ServiceProvider Provider, Guid KeyId)> SeedMiddlewareHostAsync(
        Guid tenantId,
        Guid creatorId,
        string rawSecret,
        ApiKeyEnvironment environment,
        string? allowedOrigins,
        Guid? ownerUserId,
        IHostEnvironment hostEnv,
        ICreatorSecurityAuthorityResolver authorityResolver,
        string scopes = "apikeys.view"
    )
    {
        var keyId = Guid.NewGuid();
        var keyHash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(rawSecret)));
        var options = new DbContextOptionsBuilder<SqlServerIntegrationsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        var actor = Substitute.For<ICurrentUser>();
        actor.Id.Returns(creatorId);
        actor.TenantId.Returns(tenantId);

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(hostEnv);
        services.AddSingleton<IApiKeyHostEnvironmentResolver>(
            new ApiKeyHostEnvironmentResolver(hostEnv)
        );
        services.AddScoped<IntegrationsDbContext>(_ => new SqlServerIntegrationsDbContext(
            options,
            new DatabaseOptions(),
            actor
        ));
        services.AddSingleton(authorityResolver);
        services.AddSingleton<IApiKeyCounterStore>(new InMemoryApiKeyCounterStore());
        var provider = services.BuildServiceProvider();

        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IntegrationsDbContext>();
        db.ApiKeys.Add(
            new ApiKey
            {
                Id = keyId,
                TenantId = tenantId,
                Name = "Enforcement Test Key",
                Prefix = "12345678",
                KeyHash = keyHash,
                Scopes = scopes,
                CreatedBy = creatorId,
                OwnerUserId = ownerUserId,
                Environment = environment,
                AllowedOrigins = allowedOrigins,
            }
        );
        await db.SaveChangesAsync();
        return (provider, keyId);
    }

    private static DefaultHttpContext BuildRequest(
        IServiceProvider sp,
        string rawSecret,
        string? origin
    )
    {
        var ctx = new DefaultHttpContext { RequestServices = sp };
        ctx.Request.Headers["X-API-Key"] = rawSecret;
        if (origin is not null)
            ctx.Request.Headers.Origin = origin;
        ctx.Request.Path = "/api/v1/resource";
        ctx.Connection.RemoteIpAddress = IPAddress.Parse("192.0.2.1");
        ctx.Response.Body = new MemoryStream();
        return ctx;
    }
}
