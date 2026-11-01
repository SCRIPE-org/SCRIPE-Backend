using System.Reflection;
using System.Security.Claims;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Constants;
using Core.Infrastructure.Hubs;
using Core.Infrastructure.Services;
using AwesomeAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace API.UnitTests.Hubs;

public sealed class AuditHubAuthorizationTests
{
    private static readonly Guid TenantA = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid TenantB = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    public async Task JoinTenantGroup_AllowsOnlyTenantAuthorizedByAuditViewScope()
    {
        var user = Substitute.For<ICurrentUser>();
        user.HasPermission("audit.view").Returns(true);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope.GetAccessibleTenantIdsAsync("audit.view", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>(new[] { TenantA }));
        var groups = CreateGroups();
        var hub = CreateHub(user, dataScope, groups);

        await hub.JoinTenantGroup(TenantA.ToString());

        await groups.Received(1).AddToGroupAsync("connection-1", HubGroupNames.ForTenant(TenantA), Arg.Any<CancellationToken>());
        await Assert.ThrowsAsync<HubException>(() => hub.JoinTenantGroup(TenantB.ToString()));
        await groups.DidNotReceive().AddToGroupAsync("connection-1", HubGroupNames.ForTenant(TenantB), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task JoinTenantGroup_RejectsTenantlessAdminEvenWhenScopeIsUnrestricted()
    {
        var adminId = Guid.NewGuid();
        var context = new DefaultHttpContext();
        context.User = new ClaimsPrincipal(new ClaimsIdentity(
            new[]
            {
                new Claim(ClaimTypes.NameIdentifier, adminId.ToString()),
                new Claim("admin", "true"),
            },
            "Bearer"
        ));
        var httpContextAccessor = Substitute.For<IHttpContextAccessor>();
        httpContextAccessor.HttpContext.Returns(context);

        var permissionCache = Substitute.For<IAdminPermissionCache>();
        var permissions = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "audit.view" };
        permissionCache.TryGetCachedPermissions(adminId, out Arg.Any<HashSet<string>>()!)
            .Returns(call =>
            {
                call[1] = permissions;
                return true;
            });
        permissionCache.TryGetCachedIsSystemProtectedAdmin(adminId, out Arg.Any<bool>())
            .Returns(call =>
            {
                call[1] = false;
                return true;
            });
        permissionCache.GetPermissionScopesAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyDictionary<string, string>>(
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["audit.view"] = DataScope.AllTenants,
                }
            ));

        var user = new CurrentUserService(
            httpContextAccessor,
            Substitute.For<ILogger<CurrentUserService>>(),
            Substitute.For<IIdEncryptionService>(),
            permissionCache
        );
        var dataScope = new DataScopeService(user);
        var groups = CreateGroups();
        var hub = CreateHub(user, dataScope, groups);

        await Assert.ThrowsAsync<HubException>(() => hub.JoinTenantGroup(TenantA.ToString()));

        await groups.DidNotReceive().AddToGroupAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task JoinTenantGroup_AllowsTenantAccessibleUserWithUnrestrictedScope()
    {
        var user = Substitute.For<ICurrentUser>();
        user.HasPermission("audit.view").Returns(true);
        user.CanAccessTenant(TenantA).Returns(true);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope.GetAccessibleTenantIdsAsync("audit.view", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>(null));
        var groups = CreateGroups();
        var hub = CreateHub(user, dataScope, groups);

        await hub.JoinTenantGroup(TenantA.ToString());

        await groups.Received(1).AddToGroupAsync("connection-1", HubGroupNames.ForTenant(TenantA), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task JoinTenantGroup_RejectsUnauthorizedConnectionBeforeResolvingScope()
    {
        var user = Substitute.For<ICurrentUser>();
        user.HasPermission("audit.view").Returns(false);
        var dataScope = Substitute.For<IDataScopeService>();
        var groups = CreateGroups();
        var hub = CreateHub(user, dataScope, groups);

        await Assert.ThrowsAsync<HubException>(() => hub.JoinTenantGroup(TenantA.ToString()));

        await dataScope.DidNotReceive().GetAccessibleTenantIdsAsync("audit.view", Arg.Any<CancellationToken>());
        await groups.DidNotReceive().AddToGroupAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task JoinTenantGroup_AllowsExplicitlyScopedDescendantWithoutHierarchyHeader()
    {
        var user = Substitute.For<ICurrentUser>();
        user.HasPermission("audit.view").Returns(true);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope.GetAccessibleTenantIdsAsync("audit.view", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>(new[] { TenantA, TenantB }));
        var groups = CreateGroups();
        var hub = CreateHub(user, dataScope, groups);

        await hub.JoinTenantGroup(TenantB.ToString());

        await groups.Received(1).AddToGroupAsync("connection-1", HubGroupNames.ForTenant(TenantB), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task JoinTenantGroup_RejectsMalformedTenantId()
    {
        var user = Substitute.For<ICurrentUser>();
        var groups = CreateGroups();
        var hub = CreateHub(user, Substitute.For<IDataScopeService>(), groups);

        await Assert.ThrowsAsync<HubException>(() => hub.JoinTenantGroup("not-a-guid"));

        await groups.DidNotReceive().AddToGroupAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LeaveTenantGroup_UsesTheSameTenantScopeCheck()
    {
        var user = Substitute.For<ICurrentUser>();
        user.HasPermission("audit.view").Returns(true);
        var groups = CreateGroups();
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope.GetAccessibleTenantIdsAsync("audit.view", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>(Array.Empty<Guid>()));
        var hub = CreateHub(user, dataScope, groups);

        await Assert.ThrowsAsync<HubException>(() => hub.LeaveTenantGroup(TenantA.ToString()));

        await groups.DidNotReceive().RemoveFromGroupAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task JoinGlobalGroup_RequiresProtectedSystemAdminAndAuditPermission()
    {
        var ordinaryAdmin = Substitute.For<ICurrentUser>();
        ordinaryAdmin.IsSystemProtectedAdmin.Returns(false);
        ordinaryAdmin.HasPermissionForTenant("audit.view", null).Returns(false);
        var groups = CreateGroups();
        var hub = CreateHub(ordinaryAdmin, Substitute.For<IDataScopeService>(), groups);

        await Assert.ThrowsAsync<HubException>(() => hub.JoinGlobalGroup());
        await groups.DidNotReceive().AddToGroupAsync("connection-1", HubGroupNames.Global, Arg.Any<CancellationToken>());

        var protectedAdminWithoutPermission = Substitute.For<ICurrentUser>();
        protectedAdminWithoutPermission.IsSystemProtectedAdmin.Returns(true);
        protectedAdminWithoutPermission.HasPermissionForTenant("audit.view", null).Returns(false);
        var deniedHub = CreateHub(protectedAdminWithoutPermission, Substitute.For<IDataScopeService>(), groups);

        await Assert.ThrowsAsync<HubException>(() => deniedHub.JoinGlobalGroup());
        await groups.DidNotReceive().AddToGroupAsync("connection-1", HubGroupNames.Global, Arg.Any<CancellationToken>());

        var protectedAdmin = Substitute.For<ICurrentUser>();
        protectedAdmin.IsSystemProtectedAdmin.Returns(true);
        protectedAdmin.HasPermissionForTenant("audit.view", null).Returns(true);
        var protectedAdminHub = CreateHub(protectedAdmin, Substitute.For<IDataScopeService>(), groups);

        await protectedAdminHub.JoinGlobalGroup();

        await groups.Received(1).AddToGroupAsync("connection-1", HubGroupNames.Global, Arg.Any<CancellationToken>());
    }

    [Fact]
    public void HubAndGroupMethodsRetainAuthenticationAndPermissionPolicies()
    {
        typeof(AuditHub).GetCustomAttribute<AuthorizeAttribute>().Should().NotBeNull();
        typeof(AuditHub).GetMethod(nameof(AuditHub.JoinTenantGroup))!
            .GetCustomAttribute<PermissionRequiredAttribute>()!.Permission.Should().Be("audit.view");
        typeof(AuditHub).GetMethod(nameof(AuditHub.LeaveTenantGroup))!
            .GetCustomAttribute<PermissionRequiredAttribute>()!.Permission.Should().Be("audit.view");
        typeof(AuditHub).GetMethod(nameof(AuditHub.JoinGlobalGroup))!
            .GetCustomAttribute<PlatformAdminOnlyAttribute>().Should().NotBeNull();
        typeof(AuditHub).GetMethod(nameof(AuditHub.LeaveGlobalGroup))!
            .GetCustomAttribute<PlatformAdminOnlyAttribute>().Should().NotBeNull();
    }

    [Fact]
    public async Task AuthorizationPolicies_RejectAnonymousAndTenantScopedGlobalAccess()
    {
        var permissionCache = Substitute.For<IAdminPermissionCache>();
        permissionCache.GetIsSystemProtectedAdminAsync(Arg.Any<Guid>()).Returns(false);
        permissionCache.GetPermissionsAsync(Arg.Any<Guid>()).Returns(new HashSet<string>());
        permissionCache.GetPlatformOnlyPermissionCodesAsync().Returns(new HashSet<string>());
        using var services = new ServiceCollection()
            .AddLogging()
            .AddAuthorization()
            .AddSingleton<IAuthorizationPolicyProvider, DynamicPermissionPolicyProvider>()
            .AddSingleton<IAuthorizationHandler, PermissionAuthorizationHandler>()
            .AddSingleton(permissionCache)
            .BuildServiceProvider();
        var authorization = services.GetRequiredService<IAuthorizationService>();
        var anonymous = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity());
        var tenantAdmin = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(
            new[]
            {
                new System.Security.Claims.Claim("admin", "true"),
                new System.Security.Claims.Claim("tenantId", TenantA.ToString()),
            },
            "Bearer"
        ));

        (await authorization.AuthorizeAsync(anonymous, null, "PlatformAdminPolicy")).Succeeded.Should().BeFalse();
        (await authorization.AuthorizeAsync(tenantAdmin, null, "PlatformAdminPolicy")).Succeeded.Should().BeFalse();
        (await authorization.AuthorizeAsync(tenantAdmin, null, "Permission:audit.view")).Succeeded.Should().BeFalse();
    }

    private static IGroupManager CreateGroups()
    {
        var groups = Substitute.For<IGroupManager>();
        groups.AddToGroupAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        groups.RemoveFromGroupAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        return groups;
    }

    private static AuditHub CreateHub(ICurrentUser currentUser, IDataScopeService dataScopeService, IGroupManager groups)
    {
        var hub = new AuditHub(Substitute.For<ILogger<AuditHub>>(), currentUser, dataScopeService)
        {
            Groups = groups,
            Context = Substitute.For<HubCallerContext>(),
        };
        hub.Context.ConnectionId.Returns("connection-1");
        return hub;
    }
}
