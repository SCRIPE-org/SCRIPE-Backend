using System.Reflection;
using System.Security.Claims;
using API.Controllers;
using API.Middleware;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Constants;
using Core.Infrastructure.Services;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace API.UnitTests.Controllers;

public sealed class NavigationAndTenantContextAuthTests
{
    private readonly IIdEncryptionService _idEncryption = new IdEncryptionService(
        Options.Create(new IdEncryptionOptions())
    );

    [Theory]
    [InlineData(nameof(MenusController.GetAuthorizedNavigation))]
    [InlineData(nameof(MenusController.GetAuthorizedWorkspaces))]
    [InlineData(nameof(MenusController.GetAuthorizedRoutes))]
    [InlineData(nameof(MenusController.GetActiveMenuOverrides))]
    [InlineData(nameof(MenusController.ToggleWorkspacePin))]
    public void MenusController_NavigationEndpoints_RequireAdminOnly(string methodName)
    {
        var method = typeof(MenusController).GetMethod(methodName)!;
        method.Should().NotBeNull();
        method.GetCustomAttribute<AdminOnlyAttribute>().Should().NotBeNull();
    }

    [Fact]
    public void WorkspacesController_GetAll_RequiresAdminOnlyAndMenusView()
    {
        typeof(WorkspacesController).GetCustomAttribute<AdminOnlyAttribute>().Should().NotBeNull();
        var method = typeof(WorkspacesController).GetMethod(nameof(WorkspacesController.GetAll))!;
        method.Should().NotBeNull();
        method.GetCustomAttribute<AdminOnlyAttribute>().Should().NotBeNull();
        var perm = method.GetCustomAttribute<PermissionRequiredAttribute>();
        perm.Should().NotBeNull();
        perm!.Permission.Should().Be("menus.view");
    }

    [Fact]
    public void TenantsController_GetSwitchableTenants_RequiresAdminOnlyAndDrillDownOnly()
    {
        var method = typeof(TenantsController).GetMethod(
            nameof(TenantsController.GetSwitchableTenants)
        )!;
        method.Should().NotBeNull();
        method.GetCustomAttribute<HttpGetAttribute>()!.Template.Should().Be("switchable");
        method.GetCustomAttribute<AdminOnlyAttribute>().Should().NotBeNull();
        var perms = method
            .GetCustomAttributes<PermissionRequiredAttribute>()
            .Select(a => a.Permission)
            .ToList();
        perms.Should().Equal(["tenants.drill_down"]);
    }

    [Fact]
    public async Task Middleware_RejectsInactiveOrSuspendedTargetTenant_With403()
    {
        var adminId = Guid.NewGuid();
        var callerTenantId = Guid.NewGuid();
        var targetTenantId = Guid.NewGuid();

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.IsActiveTenantAsync(targetTenantId, Arg.Any<CancellationToken>()).Returns(false);

        var services = new ServiceCollection().AddSingleton(tenantRepo).BuildServiceProvider();

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(adminId);
        currentUser.ClaimTenantId.Returns(callerTenantId);
        currentUser.HasPermission("tenants.drill_down").Returns(true);

        var hierarchy = Substitute.For<ITenantHierarchyService>();
        hierarchy
            .IsDescendantOrSameAsync(callerTenantId, targetTenantId, Arg.Any<CancellationToken>())
            .Returns(true);

        var next = Substitute.For<Func<HttpContext, Task>>();
        var middleware = new TenantContextMiddleware(
            ctx => next(ctx),
            NullLogger<TenantContextMiddleware>.Instance
        );

        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Headers["X-Tenant-Context"] = _idEncryption.Encrypt(targetTenantId);
        context.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(
            context,
            currentUser,
            _idEncryption,
            hierarchy,
            Substitute.For<ITenantContextGrantVerifier>()
        );

        context.Response.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
        await next.DidNotReceive().Invoke(Arg.Any<HttpContext>());
    }

    [Fact]
    public async Task Middleware_DeniesTenantlessNonProtectedAdmin_WithWildcardAllTenantsScopeGrant_WithoutExplicitTargetGrant()
    {
        var adminId = Guid.NewGuid();
        var targetTenantId = Guid.NewGuid();

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.IsActiveTenantAsync(targetTenantId, Arg.Any<CancellationToken>()).Returns(true);

        var scopeResolver = Substitute.For<IScopeGrantResolver>();
        scopeResolver
            .GetActiveGrantAsync(adminId, "tenants.drill_down", Arg.Any<CancellationToken>())
            .Returns(new ActiveScopeGrant(DataScope.AllTenants, DateTime.UtcNow.AddHours(1)));

        var grantRepo = Substitute.For<IOperationalScopeGrantRepository>();
        grantRepo
            .HasActiveTenantContextGrantAsync(adminId, targetTenantId, Arg.Any<CancellationToken>())
            .Returns(false);

        var services = new ServiceCollection()
            .AddSingleton(tenantRepo)
            .AddSingleton(scopeResolver)
            .AddSingleton(grantRepo)
            .BuildServiceProvider();

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(adminId);
        currentUser.ClaimTenantId.Returns((Guid?)null);
        currentUser.IsSystemProtectedAdmin.Returns(false);
        currentUser.HasPermission("tenants.drill_down").Returns(true);

        var next = Substitute.For<Func<HttpContext, Task>>();
        var middleware = new TenantContextMiddleware(
            ctx => next(ctx),
            NullLogger<TenantContextMiddleware>.Instance
        );

        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Headers["X-Tenant-Context"] = _idEncryption.Encrypt(targetTenantId);

        await middleware.InvokeAsync(
            context,
            currentUser,
            _idEncryption,
            Substitute.For<ITenantHierarchyService>(),
            Substitute.For<ITenantContextGrantVerifier>()
        );

        context.Response.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
        await next.DidNotReceive().Invoke(Arg.Any<HttpContext>());
    }

    [Fact]
    public async Task Middleware_AllowsTenantlessNonProtectedAdmin_WithExplicitTargetOperationalScopeGrant()
    {
        var adminId = Guid.NewGuid();
        var targetTenantId = Guid.NewGuid();

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.IsActiveTenantAsync(targetTenantId, Arg.Any<CancellationToken>()).Returns(true);

        var grantRepo = Substitute.For<IOperationalScopeGrantRepository>();
        grantRepo
            .HasActiveTenantContextGrantAsync(adminId, targetTenantId, Arg.Any<CancellationToken>())
            .Returns(true);

        var services = new ServiceCollection()
            .AddSingleton(tenantRepo)
            .AddSingleton(grantRepo)
            .BuildServiceProvider();

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(adminId);
        currentUser.ClaimTenantId.Returns((Guid?)null);
        currentUser.IsSystemProtectedAdmin.Returns(false);
        currentUser.HasPermission("tenants.drill_down").Returns(true);

        var next = Substitute.For<Func<HttpContext, Task>>();
        var middleware = new TenantContextMiddleware(
            ctx => next(ctx),
            NullLogger<TenantContextMiddleware>.Instance
        );

        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Headers["X-Tenant-Context"] = _idEncryption.Encrypt(targetTenantId);

        await middleware.InvokeAsync(
            context,
            currentUser,
            _idEncryption,
            Substitute.For<ITenantHierarchyService>(),
            Substitute.For<ITenantContextGrantVerifier>()
        );

        await next.Received(1).Invoke(context);
        context.Items[TenantContextRequestItemKeys.ValidatedTenantId].Should().Be(targetTenantId);
        context
            .Items[TenantContextRequestItemKeys.ValidatedContextMode]
            .Should()
            .Be(TenantContextRequestItemKeys.DrillDownMode);
    }

    [Fact]
    public async Task Middleware_MembershipSwitch_IsolatesPermissionsAndDisablesSuperAdminInCurrentUserService()
    {
        var adminId = Guid.NewGuid();
        var targetTenantId = Guid.NewGuid();

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.IsActiveTenantAsync(targetTenantId, Arg.Any<CancellationToken>()).Returns(true);

        var membershipResolver = Substitute.For<ITenantMembershipContextResolver>();
        membershipResolver
            .ResolveAsync(adminId, targetTenantId, Arg.Any<CancellationToken>())
            .Returns(
                new TenantMembershipSecurityContext(
                    ["TENANT_SUPPORT"],
                    new HashSet<string>(["venues.view"], StringComparer.OrdinalIgnoreCase)
                )
            );

        var services = new ServiceCollection()
            .AddSingleton(tenantRepo)
            .AddSingleton(membershipResolver)
            .BuildServiceProvider();

        var permCache = Substitute.For<IAdminPermissionCache>();
        permCache
            .TryGetCachedRoles(adminId, out Arg.Any<IReadOnlyList<string>?>())
            .Returns(ci =>
            {
                ci[1] = (IReadOnlyList<string>)["SUPER_ADMIN"];
                return true;
            });
        permCache
            .TryGetCachedPermissions(adminId, out Arg.Any<HashSet<string>?>())
            .Returns(ci =>
            {
                ci[1] = new HashSet<string>(
                    ["identity_context.switch", "tenants.view"],
                    StringComparer.OrdinalIgnoreCase
                );
                return true;
            });

        var context = new DefaultHttpContext { RequestServices = services };
        context.User = new ClaimsPrincipal(
            new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, adminId.ToString()),
                    new Claim("principal_type", "user"),
                    new Claim("admin", "true"),
                ],
                "Bearer"
            )
        );
        context.Request.Headers["X-Tenant-Context"] = _idEncryption.Encrypt(targetTenantId);

        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(context);
        var currentUser = new CurrentUserService(
            accessor,
            NullLogger<CurrentUserService>.Instance,
            _idEncryption,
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
            context,
            currentUser,
            _idEncryption,
            Substitute.For<ITenantHierarchyService>(),
            Substitute.For<ITenantContextGrantVerifier>()
        );

        nextCalled.Should().BeTrue();
        currentUser.ContextTenantId.Should().Be(targetTenantId);
        currentUser.IsSuperAdmin.Should().BeFalse();
        currentUser.Roles.Should().Equal(["TENANT_SUPPORT"]);
        currentUser.HasPermission("venues.view").Should().BeTrue();
        currentUser.HasPermission("tenants.view").Should().BeFalse();
    }

    [Fact]
    public async Task Middleware_MembershipSwitch_IsolatesRestrictedFieldsFromHomeAndCleansUpAfterRequest()
    {
        var adminId = Guid.NewGuid();
        var targetTenantId = Guid.NewGuid();

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.IsActiveTenantAsync(targetTenantId, Arg.Any<CancellationToken>()).Returns(true);

        var membershipResolver = Substitute.For<ITenantMembershipContextResolver>();
        membershipResolver
            .ResolveAsync(adminId, targetTenantId, Arg.Any<CancellationToken>())
            .Returns(
                new TenantMembershipSecurityContext(
                    ["CRM_REP"],
                    new HashSet<string>(
                        ["crm.opportunities.view"],
                        StringComparer.OrdinalIgnoreCase
                    ),
                    RestrictedFields: new Dictionary<string, List<string>>(
                        StringComparer.OrdinalIgnoreCase
                    )
                    {
                        ["crm.opportunities"] = ["margin", "cost"],
                    }
                )
            );

        var services = new ServiceCollection()
            .AddSingleton(tenantRepo)
            .AddSingleton(membershipResolver)
            .BuildServiceProvider();

        var permCache = Substitute.For<IAdminPermissionCache>();
        permCache
            .TryGetCachedRoles(adminId, out Arg.Any<IReadOnlyList<string>?>())
            .Returns(ci =>
            {
                ci[1] = (IReadOnlyList<string>)["HOME_ADMIN"];
                return true;
            });
        permCache
            .TryGetCachedPermissions(adminId, out Arg.Any<HashSet<string>?>())
            .Returns(ci =>
            {
                ci[1] = new HashSet<string>(
                    ["identity_context.switch", "users.view"],
                    StringComparer.OrdinalIgnoreCase
                );
                return true;
            });
        permCache
            .GetRestrictedFieldsAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(
                new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
                {
                    ["users"] = ["phone"],
                }
            );

        var context = new DefaultHttpContext { RequestServices = services };
        context.User = new ClaimsPrincipal(
            new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, adminId.ToString()),
                    new Claim("principal_type", "user"),
                    new Claim("admin", "true"),
                ],
                "Bearer"
            )
        );
        context.Request.Headers["X-Tenant-Context"] = _idEncryption.Encrypt(targetTenantId);

        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(context);
        var currentUser = new CurrentUserService(
            accessor,
            NullLogger<CurrentUserService>.Instance,
            _idEncryption,
            permCache
        );

        IReadOnlyDictionary<string, List<string>>? observedDuringRequest = null;
        var middleware = new TenantContextMiddleware(
            _ =>
            {
                observedDuringRequest = currentUser.RestrictedFields;
                return Task.CompletedTask;
            },
            NullLogger<TenantContextMiddleware>.Instance
        );

        await middleware.InvokeAsync(
            context,
            currentUser,
            _idEncryption,
            Substitute.For<ITenantHierarchyService>(),
            Substitute.For<ITenantContextGrantVerifier>()
        );

        observedDuringRequest.Should().NotBeNull();
        observedDuringRequest!.Should().ContainKey("crm.opportunities");
        observedDuringRequest!["crm.opportunities"].Should().Equal(["margin", "cost"]);
        observedDuringRequest!.Should().NotContainKey("users");

        // Subsequent invocation without X-Tenant-Context clears EffectiveRestrictedFields at entry.
        context.Request.Headers.Remove("X-Tenant-Context");
        await middleware.InvokeAsync(
            context,
            currentUser,
            _idEncryption,
            Substitute.For<ITenantHierarchyService>(),
            Substitute.For<ITenantContextGrantVerifier>()
        );

        context
            .Items.ContainsKey(TenantContextRequestItemKeys.EffectiveRestrictedFields)
            .Should()
            .BeFalse();
    }
}
