using System.Security.Claims;
using API.Controllers;
using API.Middleware;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Application.Common;
using Core.Application.Constants;
using Core.Application.Localization;
using Core.Application.Services;
using Core.Infrastructure.Hubs;
using Core.Infrastructure.Services;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using PartyKernel.Application.DTOs;
using PartyKernel.Domain.Enums;

namespace API.UnitTests.Security;

/// <summary>
/// Regression tests verifying middleware pipeline ordering, cold-cache warm-up in
/// <see cref="TenantContextMiddleware"/> (both with and without <c>X-Tenant-Context</c>),
/// PAT-scoped membership intersections in <see cref="CurrentUserService"/>, and live feature
/// enforcement inside dynamic endpoints and SignalR hubs.
/// </summary>
public sealed class MembershipPipelineAndColdCacheTests
{
    private sealed class StubProvider(params PermissionDefinition[] definitions)
        : IModulePermissionProvider
    {
        public string ModuleName => definitions.FirstOrDefault()?.RequiredModule ?? "Test";

        public IReadOnlyList<PermissionDefinition> GetPermissions() => definitions;
    }

    private static PermissionDefinition Def(
        string resource,
        string action,
        string module,
        string? requiredFeature = null
    ) =>
        new(
            Resource: resource,
            Action: action,
            DescriptionEn: $"{resource}.{action}",
            DescriptionAr: $"{resource}.{action}",
            NameEn: $"{resource}.{action}",
            NameAr: $"{resource}.{action}",
            RequiredModule: module,
            RequiredFeature: requiredFeature
        );

    private readonly IIdEncryptionService _idEncryption = new IdEncryptionService(
        Options.Create(new IdEncryptionOptions())
    );

    [Fact]
    public void MiddlewarePipeline_RegistersTenantContextBeforeMfaAndAuthorization()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "SCRIPE-Backend.slnx")))
            dir = dir.Parent;

        dir.Should().NotBeNull();
        var pipelinePath = Path.Combine(
            dir!.FullName,
            "src",
            "Host",
            "API",
            "Extensions",
            "MiddlewarePipeline.cs"
        );
        var source = File.ReadAllText(pipelinePath);

        var authnIdx = source.IndexOf("app.UseAuthentication();", StringComparison.Ordinal);
        var cidrIdx = source.IndexOf(
            "app.UseMiddleware<TrustedCidrEnforcementMiddleware>();",
            StringComparison.Ordinal
        );
        var mcpIdx = source.IndexOf(
            "app.UseMiddleware<MustChangePasswordMiddleware>();",
            StringComparison.Ordinal
        );
        var tenantCtxIdx = source.IndexOf(
            "app.UseTenantContextValidation();",
            StringComparison.Ordinal
        );
        var mfaIdx = source.IndexOf(
            "app.UseMiddleware<RequireMfaEnrollmentMiddleware>();",
            StringComparison.Ordinal
        );
        var authzIdx = source.IndexOf("app.UseAuthorization();", StringComparison.Ordinal);

        authnIdx.Should().BeGreaterThan(0);
        cidrIdx.Should().BeGreaterThan(authnIdx);
        mcpIdx.Should().BeGreaterThan(cidrIdx);
        tenantCtxIdx.Should().BeGreaterThan(mcpIdx);
        mfaIdx.Should().BeGreaterThan(tenantCtxIdx);
        authzIdx.Should().BeGreaterThan(mfaIdx);
    }

    [Fact]
    public async Task TenantContextMiddleware_UnauthenticatedRequestWithInvalidHeader_PassesThroughWithout403()
    {
        var nextCalled = false;
        var middleware = new TenantContextMiddleware(
            _ =>
            {
                nextCalled = true;
                return Task.CompletedTask;
            },
            NullLogger<TenantContextMiddleware>.Instance
        );

        var context = new DefaultHttpContext();
        context.Request.Headers["X-Tenant-Context"] = "malformed-unauthenticated-header";
        context.Response.Body = new MemoryStream();

        var anonymousUser = Substitute.For<ICurrentUser>();
        anonymousUser.IsAuthenticated.Returns(false);
        anonymousUser.Id.Returns((Guid?)null);

        await middleware.InvokeAsync(
            context,
            anonymousUser,
            _idEncryption,
            Substitute.For<ITenantHierarchyService>(),
            Substitute.For<ITenantContextGrantVerifier>()
        );

        nextCalled.Should().BeTrue();
        context.Response.StatusCode.Should().Be(StatusCodes.Status200OK);
    }

    [Fact]
    public async Task TenantContextMiddleware_ColdCacheWithoutTenantContextHeader_WarmsCacheForSynchronousChecks()
    {
        var adminId = Guid.NewGuid();
        var homeTenantId = Guid.NewGuid();
        var cachedSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var cacheLoaded = false;

        var permissionCache = Substitute.For<IAdminPermissionCache>();
        permissionCache
            .TryGetCachedPermissions(adminId, out Arg.Any<HashSet<string>?>())
            .Returns(ci =>
            {
                ci[1] = cacheLoaded ? cachedSet : null;
                return cacheLoaded;
            });
        permissionCache
            .GetPermissionsAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                cacheLoaded = true;
                cachedSet = new HashSet<string>(["medias.view"], StringComparer.OrdinalIgnoreCase);
                return cachedSet;
            });
        permissionCache
            .GetIsSystemProtectedAdminAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(false);

        var httpContext = new DefaultHttpContext
        {
            RequestServices = new ServiceCollection()
                .AddSingleton(permissionCache)
                .BuildServiceProvider(),
            User = new ClaimsPrincipal(
                new ClaimsIdentity(
                    [
                        new(ClaimTypes.NameIdentifier, adminId.ToString()),
                        new("tenantId", homeTenantId.ToString()),
                        new("principal_type", "user"),
                        new("admin", "true"),
                    ],
                    "Bearer"
                )
            ),
        };

        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(httpContext);
        var realCurrentUser = new CurrentUserService(
            accessor,
            NullLogger<CurrentUserService>.Instance,
            _idEncryption,
            permissionCache
        );

        var downstreamHasPermission = false;
        var middleware = new TenantContextMiddleware(
            _ =>
            {
                downstreamHasPermission = realCurrentUser.HasPermission("medias.view");
                return Task.CompletedTask;
            },
            NullLogger<TenantContextMiddleware>.Instance
        );

        await middleware.InvokeAsync(
            httpContext,
            realCurrentUser,
            _idEncryption,
            Substitute.For<ITenantHierarchyService>(),
            Substitute.For<ITenantContextGrantVerifier>()
        );

        await permissionCache
            .Received(1)
            .GetPermissionsAsync(adminId, Arg.Any<CancellationToken>());
        await permissionCache
            .Received(1)
            .GetIsSystemProtectedAdminAsync(adminId, Arg.Any<CancellationToken>());
        downstreamHasPermission.Should().BeTrue();
    }

    [Fact]
    public async Task TenantContextMiddleware_ColdCacheWithTenantContext_WarmsNonApiKeyAdminAndAllowsDrillDown()
    {
        var adminId = Guid.NewGuid();
        var homeTenantId = Guid.NewGuid();
        var targetTenantId = Guid.NewGuid();
        var cacheLoaded = false;
        HashSet<string> loadedPerms = ["tenants.drill_down"];

        var permissionCache = Substitute.For<IAdminPermissionCache>();
        permissionCache
            .TryGetCachedPermissions(adminId, out Arg.Any<HashSet<string>?>())
            .Returns(ci =>
            {
                ci[1] = cacheLoaded ? loadedPerms : null;
                return cacheLoaded;
            });
        permissionCache
            .GetPermissionsAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                cacheLoaded = true;
                return loadedPerms;
            });
        permissionCache
            .GetIsSystemProtectedAdminAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(false);

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.IsActiveTenantAsync(targetTenantId, Arg.Any<CancellationToken>()).Returns(true);
        var hierarchy = Substitute.For<ITenantHierarchyService>();
        hierarchy
            .IsDescendantOrSameAsync(homeTenantId, targetTenantId, Arg.Any<CancellationToken>())
            .Returns(true);

        var httpContext = new DefaultHttpContext
        {
            RequestServices = new ServiceCollection()
                .AddSingleton(permissionCache)
                .AddSingleton(tenantRepo)
                .BuildServiceProvider(),
            User = new ClaimsPrincipal(
                new ClaimsIdentity(
                    [
                        new(ClaimTypes.NameIdentifier, adminId.ToString()),
                        new("tenantId", homeTenantId.ToString()),
                        new("principal_type", "user"),
                        new("admin", "true"),
                    ],
                    "Bearer"
                )
            ),
        };
        httpContext.Request.Headers["X-Tenant-Context"] = _idEncryption.Encrypt(targetTenantId);

        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(httpContext);
        var realCurrentUser = new CurrentUserService(
            accessor,
            NullLogger<CurrentUserService>.Instance,
            _idEncryption,
            permissionCache,
            hierarchy
        );

        var nextCalled = false;
        var middleware = new TenantContextMiddleware(
            _ =>
            {
                nextCalled = true;
                return Task.CompletedTask;
            },
            NullLogger<TenantContextMiddleware>.Instance
        );

        await middleware.InvokeAsync(
            httpContext,
            realCurrentUser,
            _idEncryption,
            hierarchy,
            Substitute.For<ITenantContextGrantVerifier>()
        );

        nextCalled.Should().BeTrue();
        httpContext
            .Items[TenantContextRequestItemKeys.ValidatedTenantId]
            .Should()
            .Be(targetTenantId);
        httpContext
            .Items[TenantContextRequestItemKeys.ValidatedContextMode]
            .Should()
            .Be(TenantContextRequestItemKeys.DrillDownMode);
    }

    [Fact]
    public async Task TenantContextMiddleware_ColdCacheSkipsApiKeyAndEndUserCallers()
    {
        var permissionCache = Substitute.For<IAdminPermissionCache>();
        var middleware = new TenantContextMiddleware(
            _ => Task.CompletedTask,
            NullLogger<TenantContextMiddleware>.Instance
        );

        var apiKeyId = Guid.NewGuid();
        var apiKeyUser = Substitute.For<ICurrentUser>();
        apiKeyUser.IsAuthenticated.Returns(true);
        apiKeyUser.Id.Returns(apiKeyId);
        var apiKeyContext = new DefaultHttpContext
        {
            RequestServices = new ServiceCollection()
                .AddSingleton(permissionCache)
                .BuildServiceProvider(),
            User = new ClaimsPrincipal(
                new ClaimsIdentity(
                    [
                        new(ClaimTypes.NameIdentifier, apiKeyId.ToString()),
                        new("auth_method", "api_key"),
                        new("principal_type", "user"),
                        new("admin", "true"),
                    ],
                    "ApiKeyAuthentication"
                )
            ),
        };
        await middleware.InvokeAsync(
            apiKeyContext,
            apiKeyUser,
            _idEncryption,
            Substitute.For<ITenantHierarchyService>(),
            Substitute.For<ITenantContextGrantVerifier>()
        );

        var userId = Guid.NewGuid();
        var regularUser = Substitute.For<ICurrentUser>();
        regularUser.IsAuthenticated.Returns(true);
        regularUser.Id.Returns(userId);
        var endUserContext = new DefaultHttpContext
        {
            RequestServices = new ServiceCollection()
                .AddSingleton(permissionCache)
                .BuildServiceProvider(),
            User = new ClaimsPrincipal(
                new ClaimsIdentity(
                    [new(ClaimTypes.NameIdentifier, userId.ToString()), new("admin", "false")],
                    "Bearer"
                )
            ),
        };
        await middleware.InvokeAsync(
            endUserContext,
            regularUser,
            _idEncryption,
            Substitute.For<ITenantHierarchyService>(),
            Substitute.For<ITenantContextGrantVerifier>()
        );

        await permissionCache.DidNotReceiveWithAnyArgs().GetPermissionsAsync(default, default);
        await permissionCache
            .DidNotReceiveWithAnyArgs()
            .GetIsSystemProtectedAdminAsync(default, default);
    }

    [Fact]
    public void CurrentUserService_PersonalAccessTokenInMembershipMode_IntersectsPatScopeWithEffectivePermissions()
    {
        var adminId = Guid.NewGuid();
        var homeTenantId = Guid.NewGuid();
        var memberTenantId = Guid.NewGuid();

        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(
                new ClaimsIdentity(
                    [
                        new(ClaimTypes.NameIdentifier, adminId.ToString()),
                        new("tenantId", homeTenantId.ToString()),
                        new("principal_type", "user"),
                        new("admin", "true"),
                        new("auth_method", "pat"),
                        new("pat_scope", "crm.leads.view"),
                        new("pat_scope", "billing.manage"),
                    ],
                    "PersonalAccessToken"
                )
            ),
        };
        httpContext.Items[TenantContextRequestItemKeys.ValidatedTenantId] = memberTenantId;
        httpContext.Items[TenantContextRequestItemKeys.ValidatedContextMode] =
            TenantContextRequestItemKeys.MembershipMode;
        httpContext.Items[TenantContextRequestItemKeys.EffectivePermissions] = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase
        )
        {
            "crm.leads.view",
            "crm.deals.delete",
        };

        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(httpContext);

        var currentUser = new CurrentUserService(
            accessor,
            NullLogger<CurrentUserService>.Instance,
            _idEncryption,
            Substitute.For<IAdminPermissionCache>()
        );

        currentUser.IsPersonalAccessToken.Should().BeTrue();
        currentUser.IsMembershipContext.Should().BeTrue();
        currentUser.HasPermission("crm.leads.view").Should().BeTrue();
        currentUser.HasPermission("crm.deals.delete").Should().BeFalse();
        currentUser.HasPermission("billing.manage").Should().BeFalse();
        currentUser.Permissions.Should().Equal(["crm.leads.view"]);
    }

    [Fact]
    public async Task AuditHub_JoinTenantGroup_RequiresIdentityAuditFeatureEnabled()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(adminId);
        currentUser.IsAdmin.Returns(true);
        currentUser.IsAuthenticated.Returns(true);
        currentUser.HasPermission("audit.view").Returns(true);
        currentUser.CanAccessTenant(tenantId).Returns(true);

        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("audit.view", Arg.Any<CancellationToken>())
            .Returns(new[] { tenantId });

        var featureChecker = Substitute.For<IFeatureChecker>();
        var catalog = new PermissionCatalogCache([
            new StubProvider(Def("audit", "view", "Identity", "Identity.Audit.Enabled")),
        ]);

        var groups = Substitute.For<IGroupManager>();
        groups
            .AddToGroupAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        var hubContext = Substitute.For<IHubContext<AuditHub, IAuditHubClient>>();
        hubContext.Groups.Returns(groups);
        var registry = new AuditHubSubscriptionRegistry(
            hubContext,
            NullLogger<AuditHubSubscriptionRegistry>.Instance
        );
        var callerContext = Substitute.For<HubCallerContext>();
        callerContext.ConnectionId.Returns("conn-1");
        callerContext.User.Returns(
            new ClaimsPrincipal(
                new ClaimsIdentity([new("principal_type", "user"), new("admin", "true")], "Bearer")
            )
        );

        var hub = new AuditHub(
            NullLogger<AuditHub>.Instance,
            currentUser,
            dataScope,
            registry,
            featureChecker: featureChecker,
            permissionCatalog: catalog
        )
        {
            Context = callerContext,
            Groups = groups,
        };

        featureChecker
            .IsEnabledAsync(tenantId, "Identity.Audit.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);

        await Assert.ThrowsAsync<HubException>(() => hub.JoinTenantGroup(tenantId.ToString()));
        await groups
            .DidNotReceive()
            .AddToGroupAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());

        featureChecker
            .IsEnabledAsync(tenantId, "Identity.Audit.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);

        await hub.JoinTenantGroup(tenantId.ToString());
        await groups
            .Received(1)
            .AddToGroupAsync(
                "conn-1",
                HubGroupNames.ForTenant(tenantId),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task PartiesController_Create_RefusesWhenDynamicCreatePermissionFeatureIsDisabled()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.HasPermission("parties.create").Returns(true);

        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(tenantId, "PartyKernel.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);

        var catalog = new PermissionCatalogCache([
            new StubProvider(Def("parties", "create", "PartyKernel", "PartyKernel.Enabled")),
        ]);

        var mediator = Substitute.For<ISender>();
        var controller = new PartiesController(
            mediator,
            _idEncryption,
            currentUser,
            featureChecker,
            catalog
        )
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

        var result = await controller.Create(
            new CreatePartyRequest { Type = PartyType.Person, DisplayName = "Acme Player" },
            CancellationToken.None
        );

        result.Should().BeOfType<ForbidResult>();
        await mediator.DidNotReceiveWithAnyArgs().Send(default!, default);
    }
}
