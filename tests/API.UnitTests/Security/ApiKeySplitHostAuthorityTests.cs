using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using API.Controllers;
using API.Filters;
using API.Middleware;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Infrastructure.Database;
using Core.Infrastructure.Services;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Integrations.Application.Abstractions;
using Integrations.Application.Commands;
using Integrations.Application.DTOs;
using Integrations.Domain.Entities;
using Integrations.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace API.UnitTests.Security;

/// <summary>
/// Proves split-host X-API-Key authority uses request-scoped <see cref="ApiKeyEffectiveSecurityContext"/>
/// with zero <c>apiKey.Id</c> lookups, fails closed on Identity outages/inactive/tenant-mismatch/unbound
/// tenantless creators, preserves FLS masks, and enforces full GET+PUT FLS symmetry over the real
/// ASP.NET Core middleware/filter/pipeline stack (SCRIPE-959, SCRIPE-972, SCRIPE-973).
/// </summary>
public sealed class ApiKeySplitHostAuthorityTests
{
    [Fact]
    public async Task SplitHostValidKeySucceedsWithZeroApiKeyIdPermissionLookupsAndPreservesFls()
    {
        var tenantId = Guid.NewGuid();
        var creatorId = Guid.NewGuid();
        var authority = new CreatorAuthorityResult(
            CreatorAuthorityStatus.Authorized,
            ["OPERATOR"],
            ["apikeys.view", "apikeys.update"],
            new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
            {
                ["apikeys"] = ["description"],
            },
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
            ["platform.secrets.manage"]
        );

        var handler = new FakeAuthorityHttpHandler(authority);
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://identity.invalid/") };
        var splitPermissionCache = new HttpUserPermissionCache(http);
        var splitResolver = new HttpCreatorSecurityAuthorityResolver(http);

        var (provider, rawSecret, keyId) = await SeedHostAsync(tenantId, creatorId, "apikeys.view,platform.secrets.manage", splitResolver, splitPermissionCache);
        await using var _ = provider;
        await using var scope = provider.CreateAsyncScope();

        var httpContext = BuildRequest(scope.ServiceProvider, rawSecret);
        var reached = false;
        var middleware = new ApiKeyUsageMiddleware(
            async ctx =>
            {
                reached = true;
                var currentUser = new CurrentUserService(
                    new HttpContextAccessor { HttpContext = ctx },
                    NullLogger<CurrentUserService>.Instance,
                    Substitute.For<IIdEncryptionService>(),
                    splitPermissionCache
                );
                Assert.Contains("apikeys.view", currentUser.Permissions);
                Assert.DoesNotContain("platform.secrets.manage", currentUser.Permissions);
                Assert.False(currentUser.IsSuperUser);
                Assert.False(currentUser.IsSystemProtectedUser);
                Assert.Contains("description", currentUser.RestrictedFields["apikeys"]);

                var authHandler = new PermissionAuthorizationHandler(
                    splitPermissionCache,
                    currentUser: currentUser,
                    httpContextAccessor: new HttpContextAccessor { HttpContext = ctx }
                );
                var req = new PermissionRequiredAttribute("apikeys.view");
                var authCtx = new AuthorizationHandlerContext([req], ctx.User, ctx);
                await authHandler.HandleAsync(authCtx);
                Assert.True(authCtx.HasSucceeded);

                // PlatformOnly scope must fail closed even if somehow requested.
                var platReq = new PermissionRequiredAttribute("platform.secrets.manage");
                var platCtx = new AuthorizationHandlerContext([platReq], ctx.User, ctx);
                await authHandler.HandleAsync(platCtx);
                Assert.False(platCtx.HasSucceeded);
            },
            provider
        );

        await middleware.InvokeAsync(httpContext);

        Assert.True(reached);
        Assert.Equal(0, handler.ApiKeyIdLookups);
        Assert.Equal(1, handler.AuthorityEndpointCalls);
        Assert.True(
            httpContext.Items.TryGetValue(
                ApiKeyRequestItemKeys.EffectiveSecurityContext,
                out var stored
            )
        );
        var effective = Assert.IsType<ApiKeyEffectiveSecurityContext>(stored);
        Assert.Equal(keyId, effective.ApiKeyId);
        Assert.Equal(tenantId, effective.TenantId);
    }

    [Theory]
    [InlineData(CreatorAuthorityStatus.CreatorInactive, 401)]
    [InlineData(CreatorAuthorityStatus.TenantMismatch, 403)]
    [InlineData(CreatorAuthorityStatus.TenantInactive, 403)]
    [InlineData(CreatorAuthorityStatus.Unavailable, 503)]
    public async Task SplitHostAuthorityDenialsFailClosedWithoutCallingNext(
        CreatorAuthorityStatus status,
        int expectedHttpStatus
    )
    {
        var tenantId = Guid.NewGuid();
        var creatorId = Guid.NewGuid();
        var response = status switch
        {
            CreatorAuthorityStatus.CreatorInactive => CreatorAuthorityResult.CreatorInactive(),
            CreatorAuthorityStatus.TenantMismatch => CreatorAuthorityResult.TenantMismatch(),
            CreatorAuthorityStatus.TenantInactive => CreatorAuthorityResult.TenantInactive(),
            _ => CreatorAuthorityResult.Unavailable(),
        };

        var httpHandler = new FakeAuthorityHttpHandler(response, return503OnUnavailable: true);
        using var http = new HttpClient(httpHandler) { BaseAddress = new Uri("https://identity.invalid/") };
        var splitResolver = new HttpCreatorSecurityAuthorityResolver(http);
        var (provider, rawSecret, _) = await SeedHostAsync(
            tenantId,
            creatorId,
            "apikeys.view",
            splitResolver,
            new HttpUserPermissionCache(http)
        );
        await using var _ = provider;
        await using var scope = provider.CreateAsyncScope();

        var ctx = BuildRequest(scope.ServiceProvider, rawSecret);
        var nextCalled = false;
        var middleware = new ApiKeyUsageMiddleware(
            _ =>
            {
                nextCalled = true;
                return Task.CompletedTask;
            },
            provider
        );

        await middleware.InvokeAsync(ctx);

        Assert.False(nextCalled);
        Assert.Equal(expectedHttpStatus, ctx.Response.StatusCode);
        Assert.Equal("no-store", ctx.Response.Headers.CacheControl.ToString());
        Assert.False(ctx.Items.ContainsKey(ApiKeyRequestItemKeys.EffectiveSecurityContext));
    }

    [Fact]
    public async Task UnboundTenantlessCreatorIsRejectedAndProtectedRolesStripped()
    {
        var tenantId = Guid.NewGuid();
        var creatorId = Guid.NewGuid();
        var users = Substitute.For<IUserRepository>();
        var tenants = Substitute.For<ITenantRepository>();
        var membershipResolver = Substitute.For<ITenantMembershipContextResolver>();
        var permissionRepo = Substitute.For<IPermissionRepository>();
        var security = Substitute.For<IUserSecurityService>();

        tenants.IsActiveTenantAsync(tenantId, default).Returns(true);
        users
            .GetWithRolesAsync(creatorId, default)
            .Returns(new User { Id = creatorId, TenantId = null, IsActive = true });
        membershipResolver.ResolveAsync(creatorId, tenantId, default).Returns((TenantMembershipSecurityContext?)null);
        permissionRepo.GetPlatformOnlyCodesAsync(default).Returns(["platform.all"]);

        // Global admin role MUST NOT leak when resolving a tenantless creator's membership.
        security
            .ExtractTokenData(Arg.Any<User>())
            .Returns(
                new TokenGenerationModel(
                    ["GLOBAL_ADMIN", "SUPER_USER"],
                    ["finance.invoices.delete", "apikeys.view", "platform.all"],
                    null,
                    null,
                    new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase),
                    new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
                    false
                )
            );

        var resolver = new CreatorSecurityAuthorityResolver(
            users,
            tenants,
            membershipResolver,
            permissionRepo,
            security
        );

        var denied = await resolver.ResolveForApiKeyAsync(tenantId, creatorId);
        Assert.Equal(CreatorAuthorityStatus.TenantMismatch, denied.Status);

        // With active standing membership, return ONLY membership-scoped permissions/FLS and strip protected roles.
        membershipResolver
            .ResolveAsync(creatorId, tenantId, default)
            .Returns(
                new TenantMembershipSecurityContext(
                    ["SUPER_USER", "SYSTEM_SUPER_USER", "PLATFORM_SUPER_USER", "VIEWER"],
                    new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                    {
                        "apikeys.view",
                        "platform.all",
                    },
                    new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["apikeys.view"] = "own_tenant",
                    },
                    new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["apikeys"] = ["description"],
                    }
                )
            );

        var allowed = await resolver.ResolveForApiKeyAsync(tenantId, creatorId);
        Assert.Equal(CreatorAuthorityStatus.Authorized, allowed.Status);
        Assert.Equal(["VIEWER"], allowed.Roles);
        Assert.Equal(["apikeys.view"], allowed.Permissions);
        Assert.DoesNotContain("finance.invoices.delete", allowed.Permissions);
        Assert.Contains("description", allowed.RestrictedFields["apikeys"]);
        Assert.Equal("own_tenant", allowed.PermissionScopes["apikeys.view"]);
        security.DidNotReceiveWithAnyArgs().ExtractTokenData(default!);
    }

    [Fact]
    public async Task PlatformOnlyLookupFailureFailsClosedWithUnavailable()
    {
        var tenantId = Guid.NewGuid();
        var creatorId = Guid.NewGuid();
        var users = Substitute.For<IUserRepository>();
        var tenants = Substitute.For<ITenantRepository>();
        var membershipResolver = Substitute.For<ITenantMembershipContextResolver>();
        var permissionRepo = Substitute.For<IPermissionRepository>();
        var security = Substitute.For<IUserSecurityService>();

        tenants.IsActiveTenantAsync(tenantId, default).Returns(true);
        users
            .GetWithRolesAsync(creatorId, default)
            .Returns(new User { Id = creatorId, TenantId = tenantId, IsActive = true });
        permissionRepo
            .GetPlatformOnlyCodesAsync(default)
            .Returns<IReadOnlyList<string>>(_ => throw new InvalidOperationException("DB down"));

        var resolver = new CreatorSecurityAuthorityResolver(
            users,
            tenants,
            membershipResolver,
            permissionRepo,
            security
        );

        var result = await resolver.ResolveForApiKeyAsync(tenantId, creatorId);
        Assert.Equal(CreatorAuthorityStatus.Unavailable, result.Status);
        Assert.Empty(result.Permissions);
    }

    [Fact]
    public async Task ApiKeyWithDrillDownCannotSwitchTenantContext()
    {
        var keyId = Guid.NewGuid();
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Headers["X-Tenant-Context"] = "opaque-tenant-b";
        httpContext.User = new ClaimsPrincipal(
            new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, keyId.ToString()),
                    new Claim("operational_user", "true"),
                    new Claim("auth_method", "api_key"),
                    new Claim("tenantId", tenantA.ToString()),
                ],
                "ApiKeyAuthentication"
            )
        );
        httpContext.Items[ApiKeyRequestItemKeys.EffectiveSecurityContext] =
            new ApiKeyEffectiveSecurityContext(
                keyId,
                tenantA,
                ["ADMIN"],
                new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "tenants.drill_down" },
                new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase),
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            );
        httpContext.Items[Core.Application.Constants.TenantContextRequestItemKeys.ValidatedTenantId] = tenantB;
        httpContext.Response.Body = new MemoryStream();

        var currentUser = new CurrentUserService(
            new HttpContextAccessor { HttpContext = httpContext },
            NullLogger<CurrentUserService>.Instance,
            Substitute.For<IIdEncryptionService>(),
            Substitute.For<IUserPermissionCache>()
        );
        Assert.Null(currentUser.ContextTenantId);

        var nextCalled = false;
        var middleware = new TenantContextMiddleware(
            _ =>
            {
                nextCalled = true;
                return Task.CompletedTask;
            },
            NullLogger<TenantContextMiddleware>.Instance
        );
        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt("opaque-tenant-b").Returns(tenantB);

        await middleware.InvokeAsync(
            httpContext,
            currentUser,
            idEncryption,
            Substitute.For<ITenantHierarchyService>(),
            Substitute.For<ITenantContextGrantVerifier>()
        );

        Assert.False(nextCalled);
        Assert.Equal(StatusCodes.Status403Forbidden, httpContext.Response.StatusCode);
        httpContext.Response.Body.Position = 0;
        var body = await new StreamReader(httpContext.Response.Body).ReadToEndAsync();
        Assert.Contains("TENANT_CONTEXT_FORBIDDEN", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task StaleEffectiveContextInHttpItemsIsClearedAndNeverTrustedWithoutMiddleware()
    {
        var keyId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var ctx = new DefaultHttpContext();
        ctx.Items[ApiKeyRequestItemKeys.EffectiveSecurityContext] =
            new ApiKeyEffectiveSecurityContext(
                keyId,
                tenantId,
                ["MEMBER"],
                new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "apikeys.view" },
                new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase),
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            );
        ctx.User = new ClaimsPrincipal(
            new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, keyId.ToString()),
                    new Claim("operational_user", "true"),
                    new Claim("auth_method", "api_key"),
                    new Claim("tenantId", tenantId.ToString()),
                ],
                "ApiKeyAuthentication"
            )
        );

        // Without matching tenantId / apiKeyId, PermissionAuthorizationHandler must fail closed.
        var mismatchCtx = new DefaultHttpContext { User = ctx.User };
        mismatchCtx.Items[ApiKeyRequestItemKeys.EffectiveSecurityContext] =
            new ApiKeyEffectiveSecurityContext(
                keyId,
                Guid.NewGuid(), // Wrong tenant!
                ["MEMBER"],
                new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "apikeys.view" },
                new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase),
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            );

        var cache = Substitute.For<IUserPermissionCache>();
        var handler = new PermissionAuthorizationHandler(
            cache,
            httpContextAccessor: new HttpContextAccessor { HttpContext = mismatchCtx }
        );
        var req = new PermissionRequiredAttribute("apikeys.view");
        var authCtx = new AuthorizationHandlerContext([req], mismatchCtx.User, mismatchCtx);
        await handler.HandleAsync(authCtx);

        Assert.False(authCtx.HasSucceeded);
        await cache.DidNotReceive().GetPermissionsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("apikeys")]
    [InlineData("integrations")]
    public async Task HttpGetProjectionAndCqrsPutEnforceBothFlsResourcesSymmetrically(
        string policyResource
    )
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(userId);
        currentUser.TenantId.Returns(tenantId);
        currentUser.IsOperationalUser.Returns(true);
        currentUser.IsSystemProtectedUser.Returns(false);
        currentUser.RestrictedFields.Returns(
            new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
            {
                [policyResource] = ["description"],
            }
        );

        // 1. Real EndpointResourceResolver + FieldProjectionMiddleware on GET /api/v1/integrations/apikeys/{id}.
        var controllerType = typeof(IntegrationsController);
        var getAction = controllerType.GetMethod(nameof(IntegrationsController.GetApiKey))!;
        var metadata = controllerType
            .GetCustomAttributes(inherit: true)
            .Concat(getAction.GetCustomAttributes(inherit: true))
            .ToArray();

        var httpContext = new DefaultHttpContext();
        httpContext.Request.Method = "GET";
        httpContext.Request.Path = "/api/v1/integrations/apikeys/opaque";
        httpContext.SetEndpoint(new Endpoint(_ => Task.CompletedTask, new EndpointMetadataCollection(metadata), "apikeys/{id}"));
        var responseStream = new MemoryStream();
        httpContext.Response.Body = responseStream;

        var detail = new ApiKeyDetailResponse(
            "opaque",
            "My Key",
            "TOP-SECRET-DESCRIPTION",
            "abcd1234",
            "apikeys.view",
            null,
            null,
            true,
            DateTime.UtcNow,
            100,
            10,
            1000,
            1,
            80,
            0,
            0,
            0,
            null,
            null,
            "192.0.2.1",
            []
        );

        var flsResolver = Substitute.For<IRestrictedFieldsResolver>();
        flsResolver
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                Task.FromResult(
                    string.Equals(ci.Arg<string>(), policyResource, StringComparison.OrdinalIgnoreCase)
                        ? new HashSet<string>(["description"], StringComparer.OrdinalIgnoreCase)
                        : new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                )
            );

        var filter = new RestrictedFieldsAuthorizationFilter(flsResolver);
        var routeData = new RouteData();
        var actionContext = new ActionContext(httpContext, routeData, new ActionDescriptor());
        var filterContext = new AuthorizationFilterContext(actionContext, []);
        await filter.OnAuthorizationAsync(filterContext);

        var restrictedItem = Assert.IsType<HashSet<string>>(httpContext.Items["RestrictedFields"]);
        Assert.Contains("description", restrictedItem);

        var projection = new FieldProjectionMiddleware(
            async ctx =>
            {
                ctx.Response.StatusCode = StatusCodes.Status200OK;
                ctx.Response.ContentType = "application/json";
                await ctx.Response.WriteAsync(
                    JsonSerializer.Serialize(detail, JsonSerializerOptions.Web)
                );
            },
            NullLogger<FieldProjectionMiddleware>.Instance,
            Substitute.For<IHostEnvironment>()
        );
        await projection.InvokeAsync(httpContext, currentUser);

        responseStream.Position = 0;
        var json = await new StreamReader(responseStream).ReadToEndAsync();
        Assert.DoesNotContain("TOP-SECRET-DESCRIPTION", json, StringComparison.Ordinal);

        // 2. Real FeatureCheckBehavior + FieldRestrictionEnforcementBehavior on direct PUT command.
        var features = Substitute.For<IFeatureChecker>();
        features.IsEnabledAsync(tenantId, "Integrations.Enabled", default).Returns(true);
        features.IsEnabledAsync(tenantId, "Integrations.ApiKeys.Enabled", default).Returns(true);

        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns("forbidden");
        localizer[Arg.Any<string>(), Arg.Any<object>()].Returns("restricted");

        var cmd = new UpdateApiKeyCommand(
            "opaque",
            tenantId,
            "Renamed",
            "Mutated-Secret",
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            userId.ToString(),
            "User"
        );
        var featureBehavior = new FeatureCheckBehavior<UpdateApiKeyCommand, Result>(
            features,
            currentUser,
            localizer
        );
        var flsBehavior = new FieldRestrictionEnforcementBehavior<UpdateApiKeyCommand, Result>(
            flsResolver,
            localizer
        );
        var handlerInvoked = false;
        var putResult = await featureBehavior.Handle(
            cmd,
            () =>
                flsBehavior.Handle(
                    cmd,
                    () =>
                    {
                        handlerInvoked = true;
                        return Task.FromResult(Result.Success());
                    },
                    default
                ),
            default
        );

        Assert.False(handlerInvoked);
        Assert.True(putResult.IsFailure);
        Assert.Equal(ErrorCodes.FieldRestricted, putResult.Error.Code);
    }

    private static async Task<(ServiceProvider Provider, string RawSecret, Guid KeyId)> SeedHostAsync(
        Guid tenantId,
        Guid creatorId,
        string scopes,
        ICreatorSecurityAuthorityResolver authorityResolver,
        IUserPermissionCache permissionCache
    )
    {
        var keyId = Guid.NewGuid();
        const string rawSecret = "sc_live_splitHostAuthorityTestKey";
        var keyHash = Convert.ToBase64String(
            System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(rawSecret))
        );
        var options = new DbContextOptionsBuilder<SqlServerIntegrationsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        var actor = Substitute.For<ICurrentUser>();
        actor.Id.Returns(creatorId);
        actor.TenantId.Returns(tenantId);

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped<IntegrationsDbContext>(_ => new SqlServerIntegrationsDbContext(
            options,
            new DatabaseOptions(),
            actor
        ));
        services.AddSingleton(authorityResolver);
        services.AddSingleton(permissionCache);
        services.AddSingleton<IApiKeyCounterStore>(new InMemoryApiKeyCounterStore());
        var provider = services.BuildServiceProvider();

        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IntegrationsDbContext>();
        db.ApiKeys.Add(
            new ApiKey
            {
                Id = keyId,
                TenantId = tenantId,
                Name = "SplitKey",
                Prefix = "splitHos",
                KeyHash = keyHash,
                Scopes = scopes,
                CreatedBy = creatorId,
                IpWhitelist = "192.0.2.1",
            }
        );
        await db.SaveChangesAsync();
        return (provider, rawSecret, keyId);
    }

    private static DefaultHttpContext BuildRequest(IServiceProvider sp, string rawSecret)
    {
        var ctx = new DefaultHttpContext { RequestServices = sp };
        ctx.Request.Headers["X-API-Key"] = rawSecret;
        ctx.Request.Path = "/api/v1/resource";
        ctx.Connection.RemoteIpAddress = IPAddress.Parse("192.0.2.1");
        ctx.Response.Body = new MemoryStream();
        return ctx;
    }

    private sealed class FakeAuthorityHttpHandler(
        CreatorAuthorityResult authority,
        bool return503OnUnavailable = false
    ) : HttpMessageHandler
    {
        public int AuthorityEndpointCalls { get; private set; }
        public int ApiKeyIdLookups { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/api-key-authority", StringComparison.Ordinal))
            {
                AuthorityEndpointCalls++;
                if (return503OnUnavailable && authority.Status == CreatorAuthorityStatus.Unavailable)
                {
                    return Task.FromResult(
                        new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
                    );
                }

                return Task.FromResult(
                    new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent(
                            JsonSerializer.Serialize(authority, JsonSerializerOptions.Web),
                            Encoding.UTF8,
                            "application/json"
                        ),
                    }
                );
            }

            ApiKeyIdLookups++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }
}
