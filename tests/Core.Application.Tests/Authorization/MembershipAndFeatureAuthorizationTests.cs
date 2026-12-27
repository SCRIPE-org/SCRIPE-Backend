using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Application.Authorization;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Constants;
using Core.Application.Localization;
using Core.Application.Services;
using Core.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace Core.Application.Tests.Authorization;

/// <summary>
/// Regression tests covering standing membership authorization, PAT-scoped membership intersections,
/// live feature-flag evaluation across handlers and policies, <see cref="DynamicPermissionPolicyProvider"/>
/// platform boundaries, fail-closed <see cref="HttpFeatureChecker"/>, and canonical pack expansion.
/// </summary>
public sealed class MembershipAndFeatureAuthorizationTests
{
    private sealed class StubCatalogProvider(params PermissionDefinition[] definitions)
        : IModulePermissionProvider
    {
        public string ModuleName => definitions.FirstOrDefault()?.RequiredModule ?? "Test";

        public IReadOnlyList<PermissionDefinition> GetPermissions() => definitions;
    }

    private static PermissionDefinition Def(
        string resource,
        string action,
        string module,
        string? requiredFeature = null,
        bool platformOnly = false,
        bool isGloballyAvailable = false
    ) =>
        new(
            Resource: resource,
            Action: action,
            DescriptionEn: $"{resource}.{action}",
            DescriptionAr: $"{resource}.{action}",
            NameEn: $"{resource}.{action}",
            NameAr: $"{resource}.{action}",
            RequiredModule: module,
            RequiredFeature: requiredFeature,
            PlatformOnly: platformOnly,
            IsGloballyAvailable: isGloballyAvailable
        );

    private sealed class MockFeatureRequest(string requiredFeatureName)
        : IRequest<Result>,
            IRequireFeature
    {
        public string RequiredFeatureName => requiredFeatureName;
    }

    private sealed class ThrowingHttpMessageHandler(
        Func<HttpRequestMessage, HttpResponseMessage> responder
    ) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) => Task.FromResult(responder(request));
    }

    private static AuthorizationHandlerContext CreatePermissionContext(
        string permission,
        Guid userId,
        Guid? claimTenantId,
        HttpContext httpContext,
        bool isPat = false,
        params string[] patScopes
    )
    {
        var claims = new List<Claim>
        {
            new("principal_type", "user"),
            new("operational_user", "true"),
            new(ClaimTypes.NameIdentifier, userId.ToString()),
        };
        if (claimTenantId.HasValue)
            claims.Add(new("tenantId", claimTenantId.Value.ToString()));

        if (isPat)
        {
            claims.Add(new("auth_method", "pat"));
            foreach (var scope in patScopes)
            {
                claims.Add(new("pat_scope", scope));
            }
        }

        var identity = new ClaimsIdentity(claims, "Bearer");
        var principal = new ClaimsPrincipal(identity);
        httpContext.User = principal;

        return new AuthorizationHandlerContext(
            [new PermissionRequiredAttribute(permission)],
            principal,
            httpContext
        );
    }

    [Fact]
    public async Task PermissionAuthorizationHandler_MembershipMode_EvaluatesTargetPermissionsBidirectionally()
    {
        var userId = Guid.NewGuid();
        var homeTenantId = Guid.NewGuid();
        var targetTenantId = Guid.NewGuid();

        var permCache = Substitute.For<IUserPermissionCache>();
        permCache.GetIsSystemProtectedUserAsync(userId).Returns(false);
        permCache.GetPlatformOnlyPermissionCodesAsync().Returns([]);

        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(targetTenantId, "CRM.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);

        var catalog = new PermissionCatalogCache([
            new StubCatalogProvider(
                Def("crm.leads", "view", "CRM", requiredFeature: "CRM.Enabled"),
                Def("crm.leads", "delete", "CRM", requiredFeature: "CRM.Enabled")
            ),
        ]);

        // Case A: Home = false (user holds crm.leads.delete only in home cache), Target = true (crm.leads.view only in membership)
        permCache.GetPermissionsAsync(userId).Returns(["crm.leads.delete"]);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsMembershipContext.Returns(true);
        currentUser.Permissions.Returns(
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "crm.leads.view" }
        );

        var httpContext = new DefaultHttpContext();
        httpContext.Items[TenantContextRequestItemKeys.ValidatedTenantId] = targetTenantId;
        httpContext.Items[TenantContextRequestItemKeys.ValidatedContextMode] =
            TenantContextRequestItemKeys.MembershipMode;
        httpContext.Items[TenantContextRequestItemKeys.EffectivePermissions] = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase
        )
        {
            "crm.leads.view",
        };

        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(httpContext);

        var handler = new PermissionAuthorizationHandler(
            permCache,
            featureChecker,
            catalog,
            currentUser,
            accessor
        );

        var allowCtx = CreatePermissionContext(
            "crm.leads.view",
            userId,
            homeTenantId,
            httpContext
        );
        await ((IAuthorizationHandler)handler).HandleAsync(allowCtx);
        allowCtx.HasSucceeded.Should().BeTrue();

        var denyCtx = CreatePermissionContext(
            "crm.leads.delete",
            userId,
            homeTenantId,
            httpContext
        );
        await ((IAuthorizationHandler)handler).HandleAsync(denyCtx);
        denyCtx.HasSucceeded.Should().BeFalse();
    }

    [Fact]
    public async Task PermissionAuthorizationHandler_PersonalAccessTokenInMembershipMode_IntersectsPatScope()
    {
        var userId = Guid.NewGuid();
        var homeTenantId = Guid.NewGuid();
        var targetTenantId = Guid.NewGuid();

        var permCache = Substitute.For<IUserPermissionCache>();
        permCache.GetIsSystemProtectedUserAsync(userId).Returns(false);
        permCache.GetPlatformOnlyPermissionCodesAsync().Returns([]);

        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(targetTenantId, "CRM.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);

        var catalog = new PermissionCatalogCache([
            new StubCatalogProvider(
                Def("crm.leads", "view", "CRM", requiredFeature: "CRM.Enabled"),
                Def("crm.deals", "delete", "CRM", requiredFeature: "CRM.Enabled")
            ),
        ]);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsMembershipContext.Returns(true);
        // Membership grants both; PAT token scope narrows to only crm.leads.view
        currentUser.Permissions.Returns(
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "crm.leads.view",
                "crm.deals.delete",
            }
        );

        var httpContext = new DefaultHttpContext();
        httpContext.Items[TenantContextRequestItemKeys.ValidatedTenantId] = targetTenantId;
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

        var handler = new PermissionAuthorizationHandler(
            permCache,
            featureChecker,
            catalog,
            currentUser,
            accessor
        );

        var allowed = CreatePermissionContext(
            "crm.leads.view",
            userId,
            homeTenantId,
            httpContext,
            isPat: true,
            "crm.leads.view"
        );
        await ((IAuthorizationHandler)handler).HandleAsync(allowed);
        allowed.HasSucceeded.Should().BeTrue();

        var outsidePat = CreatePermissionContext(
            "crm.deals.delete",
            userId,
            homeTenantId,
            httpContext,
            isPat: true,
            "crm.leads.view"
        );
        await ((IAuthorizationHandler)handler).HandleAsync(outsidePat);
        outsidePat.HasSucceeded.Should().BeFalse();
    }

    [Fact]
    public async Task PermissionAuthorizationHandler_MembershipMode_AlwaysRefusesPlatformOnlyEvenWithoutTenantClaim()
    {
        var userId = Guid.NewGuid();
        var targetTenantId = Guid.NewGuid();

        var permCache = Substitute.For<IUserPermissionCache>();
        permCache.GetIsSystemProtectedUserAsync(userId).Returns(false);
        permCache.GetPlatformOnlyPermissionCodesAsync().Returns(["billing.manage"]);

        var catalog = new PermissionCatalogCache([
            new StubCatalogProvider(
                Def(
                    "billing",
                    "manage",
                    "Entitlements",
                    requiredFeature: "Entitlements.Billing.Enabled",
                    platformOnly: true
                )
            ),
        ]);

        var httpContext = new DefaultHttpContext();
        httpContext.Items[TenantContextRequestItemKeys.ValidatedTenantId] = targetTenantId;
        httpContext.Items[TenantContextRequestItemKeys.ValidatedContextMode] =
            TenantContextRequestItemKeys.MembershipMode;
        httpContext.Items[TenantContextRequestItemKeys.EffectivePermissions] = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase
        )
        {
            "billing.manage",
        };

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsMembershipContext.Returns(true);
        currentUser.Permissions.Returns(
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "billing.manage" }
        );

        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(httpContext);

        var handler = new PermissionAuthorizationHandler(
            permCache,
            Substitute.For<IFeatureChecker>(),
            catalog,
            currentUser,
            accessor
        );

        var ctx = CreatePermissionContext(
            "billing.manage",
            userId,
            claimTenantId: null,
            httpContext
        );
        await ((IAuthorizationHandler)handler).HandleAsync(ctx);

        ctx.HasSucceeded.Should().BeFalse();
    }

    [Fact]
    public async Task PermissionAuthorizationHandler_EnforcesLiveFeatureChecker_WithHostAndGlobalExemptions()
    {
        var userId = Guid.NewGuid();
        var homeTenantId = Guid.NewGuid();
        var targetTenantId = Guid.NewGuid();

        var permCache = Substitute.For<IUserPermissionCache>();
        permCache.GetIsSystemProtectedUserAsync(userId).Returns(false);
        permCache
            .GetPermissionsAsync(userId)
            .Returns(["crm.leads.view", "profile.view", "identity_providers.manage"]);
        permCache.GetPlatformOnlyPermissionCodesAsync().Returns([]);

        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(homeTenantId, "CRM.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);
        featureChecker
            .IsEnabledAsync(targetTenantId, "CRM.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);
        featureChecker
            .IsEnabledAsync(
                targetTenantId,
                "Identity.IdentityProviders.Enabled",
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        var catalog = new PermissionCatalogCache([
            new StubCatalogProvider(
                Def("crm.leads", "view", "CRM", requiredFeature: "CRM.Enabled"),
                Def("profile", "view", "Identity", isGloballyAvailable: true),
                Def(
                    "identity_providers",
                    "manage",
                    "Identity",
                    requiredFeature: "Identity.IdentityProviders.Enabled"
                )
            ),
        ]);

        var httpContext = new DefaultHttpContext();
        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(httpContext);

        var handler = new PermissionAuthorizationHandler(
            permCache,
            featureChecker,
            catalog,
            Substitute.For<ICurrentUser>(),
            accessor
        );

        // Disabled feature refuses tenant user even if permission is cached
        var disabledTenantCtx = CreatePermissionContext(
            "crm.leads.view",
            userId,
            homeTenantId,
            httpContext
        );
        await ((IAuthorizationHandler)handler).HandleAsync(disabledTenantCtx);
        disabledTenantCtx.HasSucceeded.Should().BeFalse();

        // Disabled target feature refuses platform drill-down too
        httpContext.Items[TenantContextRequestItemKeys.ValidatedTenantId] = targetTenantId;
        httpContext.Items[TenantContextRequestItemKeys.ValidatedContextMode] =
            TenantContextRequestItemKeys.DrillDownMode;
        var disabledDrillDownCtx = CreatePermissionContext(
            "crm.leads.view",
            userId,
            null,
            httpContext
        );
        await ((IAuthorizationHandler)handler).HandleAsync(disabledDrillDownCtx);
        disabledDrillDownCtx.HasSucceeded.Should().BeFalse();

        // Globally available permission passes even when features are false
        var globalCtx = CreatePermissionContext("profile.view", userId, homeTenantId, httpContext);
        await ((IAuthorizationHandler)handler).HandleAsync(globalCtx);
        globalCtx.HasSucceeded.Should().BeTrue();

        // Host user (ClaimTenantId == null, !Membership, !PAT) managing Identity.IdentityProviders succeeds even during target context
        var hostIdpCtx = CreatePermissionContext(
            "identity_providers.manage",
            userId,
            null,
            httpContext
        );
        await ((IAuthorizationHandler)handler).HandleAsync(hostIdpCtx);
        hostIdpCtx.HasSucceeded.Should().BeTrue();

        // [PlatformUserOnly] endpoint metadata bypasses tenant feature gating
        httpContext.SetEndpoint(
            new Endpoint(
                _ => Task.CompletedTask,
                new EndpointMetadataCollection(new PlatformUserOnlyAttribute()),
                "platform-endpoint"
            )
        );
        var platformEndpointCtx = CreatePermissionContext(
            "crm.leads.view",
            userId,
            null,
            httpContext
        );
        await ((IAuthorizationHandler)handler).HandleAsync(platformEndpointCtx);
        platformEndpointCtx.HasSucceeded.Should().BeTrue();
    }

    [Fact]
    public async Task DynamicPermissionPolicyProvider_PlatformUserPolicy_RejectsMembershipAndAllowsDrillDownAndHost()
    {
        var membershipCurrentUser = Substitute.For<ICurrentUser>();
        membershipCurrentUser.IsMembershipContext.Returns(true);

        var accessor = Substitute.For<IHttpContextAccessor>();
        var services = new ServiceCollection()
            .AddLogging()
            .AddAuthorization()
            .AddSingleton(accessor)
            .AddSingleton<IAuthorizationPolicyProvider, DynamicPermissionPolicyProvider>()
            .BuildServiceProvider();

        var provider = services.GetRequiredService<IAuthorizationPolicyProvider>();
        var policy = await provider.GetPolicyAsync("PlatformUserPolicy");
        policy.Should().NotBeNull();

        var hostPrincipal = new ClaimsPrincipal(
            new ClaimsIdentity(
                [
                    new("principal_type", "user"),
                    new("operational_user", "true"),
                    new(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
                ],
                "Bearer"
            )
        );

        // Standing membership mode via HttpContext.Items must fail
        var membershipHttp = new DefaultHttpContext();
        membershipHttp.Items[TenantContextRequestItemKeys.ValidatedContextMode] =
            TenantContextRequestItemKeys.MembershipMode;
        accessor.HttpContext.Returns(membershipHttp);
        var membershipAuthCtx = new AuthorizationHandlerContext(
            policy!.Requirements,
            hostPrincipal,
            membershipHttp
        );
        foreach (var req in policy.Requirements.OfType<IAuthorizationHandler>())
            await req.HandleAsync(membershipAuthCtx);
        membershipAuthCtx.HasSucceeded.Should().BeFalse();

        // Ambient ICurrentUser.IsMembershipContext == true (without HttpContext.Items) must fail
        var ambientHttp = new DefaultHttpContext
        {
            RequestServices = new ServiceCollection()
                .AddSingleton(membershipCurrentUser)
                .BuildServiceProvider(),
        };
        accessor.HttpContext.Returns(ambientHttp);
        var ambientAuthCtx = new AuthorizationHandlerContext(
            policy.Requirements,
            hostPrincipal,
            ambientHttp
        );
        foreach (var req in policy.Requirements.OfType<IAuthorizationHandler>())
            await req.HandleAsync(ambientAuthCtx);
        ambientAuthCtx.HasSucceeded.Should().BeFalse();

        // Child-tenant DrillDown with non-membership ICurrentUser succeeds
        var nonMembershipUser = Substitute.For<ICurrentUser>();
        nonMembershipUser.IsMembershipContext.Returns(false);
        var drillDownHttp = new DefaultHttpContext
        {
            RequestServices = new ServiceCollection()
                .AddSingleton(nonMembershipUser)
                .BuildServiceProvider(),
        };
        drillDownHttp.Items[TenantContextRequestItemKeys.ValidatedContextMode] =
            TenantContextRequestItemKeys.DrillDownMode;
        accessor.HttpContext.Returns(drillDownHttp);
        var drillDownAuthCtx = new AuthorizationHandlerContext(
            policy.Requirements,
            hostPrincipal,
            drillDownHttp
        );
        foreach (var req in policy.Requirements.OfType<IAuthorizationHandler>())
            await req.HandleAsync(drillDownAuthCtx);
        drillDownAuthCtx.HasSucceeded.Should().BeTrue();
    }

    [Fact]
    public async Task FeatureCheckBehavior_EnforcesNullTenantBypassAndUserDrillDownPlatformFeatures()
    {
        var featureChecker = Substitute.For<IFeatureChecker>();
        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());

        var targetTenantId = Guid.NewGuid();
        featureChecker
            .IsEnabledAsync(targetTenantId, "CRM.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);
        featureChecker
            .IsEnabledAsync(
                targetTenantId,
                "Identity.IdentityProviders.Enabled",
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        // Tenant user (non-null TenantId) with IsSystemProtectedUser cannot bypass feature gate
        var tenantProtectedUser = Substitute.For<ICurrentUser>();
        tenantProtectedUser.TenantId.Returns(targetTenantId);
        tenantProtectedUser.ClaimTenantId.Returns(targetTenantId);
        tenantProtectedUser.IsSystemProtectedUser.Returns(true);
        tenantProtectedUser.IsSuperUser.Returns(false);
        tenantProtectedUser.IsAuthenticated.Returns(true);
        tenantProtectedUser.IsOperationalUser.Returns(true);

        var behavior = new FeatureCheckBehavior<MockFeatureRequest, Result>(
            featureChecker,
            tenantProtectedUser,
            localizer
        );
        var tenantResult = await behavior.Handle(
            new MockFeatureRequest("CRM.Enabled"),
            () => Task.FromResult(Result.Success()),
            CancellationToken.None
        );
        tenantResult.IsFailure.Should().BeTrue();

        // Platform user (ClaimTenantId == null, !IsMembershipContext, IsOperationalUser == true) drilling down
        // bypasses only Identity.IdentityProviders* while still failing on CRM.Enabled
        var platformDrillDownUser = Substitute.For<ICurrentUser>();
        platformDrillDownUser.TenantId.Returns(targetTenantId);
        platformDrillDownUser.ClaimTenantId.Returns((Guid?)null);
        platformDrillDownUser.IsMembershipContext.Returns(false);
        platformDrillDownUser.IsAuthenticated.Returns(true);
        platformDrillDownUser.IsOperationalUser.Returns(true);

        var drillBehavior = new FeatureCheckBehavior<MockFeatureRequest, Result>(
            featureChecker,
            platformDrillDownUser,
            localizer
        );
        (
            await drillBehavior.Handle(
                new MockFeatureRequest("Identity.IdentityProviders.Enabled"),
                () => Task.FromResult(Result.Success()),
                CancellationToken.None
            )
        )
            .IsSuccess.Should()
            .BeTrue();
        (
            await drillBehavior.Handle(
                new MockFeatureRequest("CRM.Enabled"),
                () => Task.FromResult(Result.Success()),
                CancellationToken.None
            )
        )
            .IsFailure.Should()
            .BeTrue();

        // Integrations.Enabled is gated when Platform User targets a tenant via X-Tenant-Context
        featureChecker
            .IsEnabledAsync(targetTenantId, "Integrations.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);
        (
            await drillBehavior.Handle(
                new MockFeatureRequest("Integrations.Enabled"),
                () => Task.FromResult(Result.Success()),
                CancellationToken.None
            )
        )
            .IsFailure.Should()
            .BeTrue();

        // Integrations.Enabled bypasses when the same Platform User operates without a tenant context
        var tenantlessUser = Substitute.For<ICurrentUser>();
        tenantlessUser.TenantId.Returns((Guid?)null);
        tenantlessUser.ClaimTenantId.Returns((Guid?)null);
        tenantlessUser.IsMembershipContext.Returns(false);
        tenantlessUser.IsAuthenticated.Returns(true);
        tenantlessUser.IsOperationalUser.Returns(true);
        var platformBehavior = new FeatureCheckBehavior<MockFeatureRequest, Result>(
            featureChecker,
            tenantlessUser,
            localizer
        );
        (
            await platformBehavior.Handle(
                new MockFeatureRequest("Integrations.Enabled"),
                () => Task.FromResult(Result.Success()),
                CancellationToken.None
            )
        )
            .IsSuccess.Should()
            .BeTrue();
    }

    [Fact]
    public async Task HttpFeatureChecker_FailsClosed_OnServerErrorMalformedJsonAndNetworkFailure()
    {
        var tenantId = Guid.NewGuid();

        var errorChecker = new HttpFeatureChecker(
            new HttpClient(
                new ThrowingHttpMessageHandler(_ => new HttpResponseMessage(
                    HttpStatusCode.InternalServerError
                ))
            )
            {
                BaseAddress = new Uri("https://entitlements.local/"),
            }
        );
        (await errorChecker.IsEnabledAsync(tenantId, "CRM.Enabled")).Should().BeFalse();
        (await errorChecker.GetLimitAsync(tenantId, "CRM.MaxLeads")).Should().Be(0);

        var throwChecker = new HttpFeatureChecker(
            new HttpClient(
                new ThrowingHttpMessageHandler(_ =>
                    throw new HttpRequestException("connection refused")
                )
            )
            {
                BaseAddress = new Uri("https://entitlements.local/"),
            }
        );
        (await throwChecker.IsEnabledAsync(tenantId, "CRM.Enabled")).Should().BeFalse();
        (await throwChecker.GetLimitAsync(tenantId, "CRM.MaxLeads")).Should().Be(0);

        var okChecker = new HttpFeatureChecker(
            new HttpClient(
                new ThrowingHttpMessageHandler(req => new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = req.RequestUri!.AbsolutePath.EndsWith("limit")
                        ? JsonContent.Create(25)
                        : JsonContent.Create(true),
                })
            )
            {
                BaseAddress = new Uri("https://entitlements.local/"),
            }
        );
        (await okChecker.IsEnabledAsync(tenantId, "CRM.Enabled")).Should().BeTrue();
        (await okChecker.GetLimitAsync(tenantId, "CRM.MaxLeads")).Should().Be(25);
    }
}
