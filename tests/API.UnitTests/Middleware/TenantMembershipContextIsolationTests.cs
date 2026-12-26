using System.Security.Claims;
using API.Middleware;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Application.Authorization;
using Core.Application.Constants;
using Core.Application.Services;
using Core.Infrastructure.Services;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace API.UnitTests.Middleware;

/// <summary>
/// End-to-end middleware and authorization-pipeline tests for <c>MR-07</c> cross-tenant
/// standing membership <see cref="TenantContextRequestItemKeys.EffectiveRestrictedFields"/>
/// isolation through <see cref="TenantContextMiddleware"/>, <see cref="CurrentUserService"/>,
/// and <see cref="PermissionAuthorizationHandler"/>, plus <c>PAT ∩ MembershipMode</c> enforcement.
/// </summary>
public sealed class TenantMembershipContextIsolationTests
{
    private sealed class StubProvider(params PermissionDefinition[] definitions)
        : IModulePermissionProvider
    {
        public string ModuleName => definitions.FirstOrDefault()?.RequiredModule ?? "Test";

        public IReadOnlyList<PermissionDefinition> GetPermissions() => definitions;
    }

    [Fact]
    public async Task TenantContextMiddleware_MR07_PopulatesTargetMembershipFlsAndIsolatesHomeTenantRestrictions()
    {
        var adminId = Guid.NewGuid();
        var homeTenantA = Guid.NewGuid();
        var targetTenantB = Guid.NewGuid();

        var homePerms = new HashSet<string>(
            ["identity_context.switch", "crm.leads.delete"],
            StringComparer.OrdinalIgnoreCase
        );
        var permCache = Substitute.For<IAdminPermissionCache>();
        permCache.GetPermissionsAsync(adminId, Arg.Any<CancellationToken>()).Returns(homePerms);
        permCache
            .TryGetCachedPermissions(adminId, out Arg.Any<HashSet<string>?>())
            .Returns(ci =>
            {
                ci[1] = homePerms;
                return true;
            });
        permCache
            .GetIsSystemProtectedAdminAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(false);
        permCache
            .GetRestrictedFieldsAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(
                new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
                {
                    ["contacts"] = ["nationalId"],
                }
            );
        permCache.GetPlatformOnlyPermissionCodesAsync(Arg.Any<CancellationToken>()).Returns([]);

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.IsActiveTenantAsync(targetTenantB, Arg.Any<CancellationToken>()).Returns(true);

        var membershipResolver = Substitute.For<ITenantMembershipContextResolver>();
        membershipResolver
            .ResolveAsync(adminId, targetTenantB, Arg.Any<CancellationToken>())
            .Returns(
                new TenantMembershipSecurityContext(
                    Roles: ["T_SCRIPE_CRM_MANAGER"],
                    Permissions: new HashSet<string>(
                        ["crm.leads.view"],
                        StringComparer.OrdinalIgnoreCase
                    ),
                    PermissionScopes: new Dictionary<string, string>(
                        StringComparer.OrdinalIgnoreCase
                    )
                    {
                        ["crm.leads.view"] = "hierarchy",
                    },
                    RestrictedFields: new Dictionary<string, List<string>>(
                        StringComparer.OrdinalIgnoreCase
                    )
                    {
                        ["crm.opportunities"] = ["estimatedAmount", "closeNotes"],
                        ["users"] = ["phoneNumber"],
                    }
                )
            );

        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt("enc-tenant-b").Returns(targetTenantB);

        var httpContext = new DefaultHttpContext();
        httpContext.Request.Headers["X-Tenant-Context"] = "enc-tenant-b";
        httpContext.User = BuildPrincipal(adminId, homeTenantA, isPat: false);
        httpContext.RequestServices = new ServiceCollection()
            .AddSingleton(permCache)
            .AddSingleton(tenantRepo)
            .AddSingleton(membershipResolver)
            .BuildServiceProvider();

        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(httpContext);

        var currentUser = new CurrentUserService(
            accessor,
            NullLogger<CurrentUserService>.Instance,
            idEncryption,
            permCache
        );

        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(homeTenantA, "CRM.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);
        featureChecker
            .IsEnabledAsync(targetTenantB, "CRM.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);

        var catalog = new PermissionCatalogCache([
            new StubProvider(
                new("crm.leads", "view", "", "", "", "", "CRM", "CRM", "CRM.Enabled"),
                new("crm.leads", "delete", "", "", "", "", "CRM", "CRM", "CRM.Enabled")
            ),
        ]);

        var nextCalled = false;
        IReadOnlyDictionary<string, List<string>>? observedRestricted = null;
        bool observedMembershipMode = false;
        bool targetViewAllowed = false;
        bool homeDeleteAllowed = true;

        var middleware = new TenantContextMiddleware(
            async ctx =>
            {
                nextCalled = true;
                observedMembershipMode = currentUser.IsMembershipContext;
                observedRestricted = currentUser.RestrictedFields;

                var authHandler = new PermissionAuthorizationHandler(
                    permCache,
                    featureChecker,
                    catalog,
                    currentUser,
                    accessor
                );

                var viewAuth = new AuthorizationHandlerContext(
                    [new PermissionRequiredAttribute("crm.leads.view")],
                    ctx.User,
                    ctx
                );
                await ((IAuthorizationHandler)authHandler).HandleAsync(viewAuth);
                targetViewAllowed = viewAuth.HasSucceeded;

                var deleteAuth = new AuthorizationHandlerContext(
                    [new PermissionRequiredAttribute("crm.leads.delete")],
                    ctx.User,
                    ctx
                );
                await ((IAuthorizationHandler)authHandler).HandleAsync(deleteAuth);
                homeDeleteAllowed = deleteAuth.HasSucceeded;
            },
            NullLogger<TenantContextMiddleware>.Instance
        );

        await middleware.InvokeAsync(
            httpContext,
            currentUser,
            idEncryption,
            Substitute.For<ITenantHierarchyService>(),
            Substitute.For<ITenantContextGrantVerifier>()
        );

        nextCalled.Should().BeTrue();
        observedMembershipMode.Should().BeTrue();
        observedRestricted.Should().NotBeNull();
        observedRestricted!
            ["crm.opportunities"]
            .Should()
            .BeEquivalentTo(["estimatedAmount", "closeNotes"]);
        observedRestricted["users"].Should().BeEquivalentTo(["phoneNumber"]);
        // Home Tenant A restriction ("contacts") must NOT bleed into Target Tenant B membership context
        observedRestricted.Should().NotContainKey("contacts");
        targetViewAllowed.Should().BeTrue();
        homeDeleteAllowed.Should().BeFalse();
    }

    [Fact]
    public async Task TenantContextMiddleware_PatAndInactiveTenant_EnforcesIntersectionAndClearsContextOnRefusal()
    {
        var adminId = Guid.NewGuid();
        var homeTenantA = Guid.NewGuid();
        var inactiveTenantId = Guid.NewGuid();

        var permCache = Substitute.For<IAdminPermissionCache>();
        permCache
            .GetPermissionsAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(["identity_context.switch"]);
        permCache
            .GetIsSystemProtectedAdminAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(true);

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .IsActiveTenantAsync(inactiveTenantId, Arg.Any<CancellationToken>())
            .Returns(false);

        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt("enc-inactive").Returns(inactiveTenantId);

        var httpContext = new DefaultHttpContext();
        httpContext.Response.Body = new MemoryStream();
        httpContext.Request.Headers["X-Tenant-Context"] = "enc-inactive";
        httpContext.Items[TenantContextRequestItemKeys.EffectiveRestrictedFields] = new Dictionary<
            string,
            List<string>
        >
        {
            ["stale"] = ["field"],
        };
        httpContext.User = BuildPrincipal(
            adminId,
            homeTenantA,
            isPat: true,
            "identity_context.switch"
        );
        httpContext.RequestServices = new ServiceCollection()
            .AddSingleton(permCache)
            .AddSingleton(tenantRepo)
            .BuildServiceProvider();

        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(httpContext);
        var currentUser = new CurrentUserService(
            accessor,
            NullLogger<CurrentUserService>.Instance,
            idEncryption,
            permCache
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
            currentUser,
            idEncryption,
            Substitute.For<ITenantHierarchyService>(),
            Substitute.For<ITenantContextGrantVerifier>()
        );

        nextCalled.Should().BeFalse();
        httpContext.Response.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
        httpContext
            .Items.ContainsKey(TenantContextRequestItemKeys.EffectiveRestrictedFields)
            .Should()
            .BeFalse();
        httpContext
            .Items.ContainsKey(TenantContextRequestItemKeys.ValidatedContextMode)
            .Should()
            .BeFalse();
    }

    private static ClaimsPrincipal BuildPrincipal(
        Guid adminId,
        Guid homeTenantId,
        bool isPat,
        params string[] patScopes
    )
    {
        var claims = new List<Claim>
        {
            new("principal_type", "user"),
            new("admin", "true"),
            new(ClaimTypes.NameIdentifier, adminId.ToString()),
            new("tenantId", homeTenantId.ToString()),
        };
        if (isPat)
        {
            claims.Add(new("auth_method", "pat"));
            foreach (var scope in patScopes)
                claims.Add(new("pat_scope", scope));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer"));
    }
}
