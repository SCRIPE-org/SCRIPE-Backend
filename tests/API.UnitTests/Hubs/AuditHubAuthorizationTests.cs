using System.Reflection;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Constants;
using Core.Infrastructure.Hubs;
using Microsoft.AspNetCore.Authorization;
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
        user.CanAccessTenant(TenantA).Returns(true);
        user.CanAccessTenant(TenantB).Returns(false);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("audit.view", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>(new[] { TenantA }));
        var groups = CreateGroups();
        var hub = CreateHub(user, dataScope, groups);

        await hub.JoinTenantGroup(TenantA.ToString());

        await groups
            .Received(1)
            .AddToGroupAsync(
                "connection-1",
                HubGroupNames.ForTenant(TenantA),
                Arg.Any<CancellationToken>()
            );
        await Assert.ThrowsAsync<HubException>(() => hub.JoinTenantGroup(TenantB.ToString()));
        await groups
            .DidNotReceive()
            .AddToGroupAsync(
                "connection-1",
                HubGroupNames.ForTenant(TenantB),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task JoinTenantGroup_DeniesTenantlessNonProtectedUserWithUnrestrictedScopeWithoutTenantAccess()
    {
        var user = Substitute.For<ICurrentUser>();
        user.HasPermission("audit.view").Returns(true);
        user.IsAuthenticated.Returns(true);
        user.IsOperationalUser.Returns(true);
        user.IsSystemProtectedUser.Returns(false);
        user.TenantId.Returns((Guid?)null);
        user.CanAccessTenant(TenantA).Returns(false);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("audit.view", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>(null));
        var groups = CreateGroups();
        var hub = CreateHub(user, dataScope, groups);

        await Assert.ThrowsAsync<HubException>(() => hub.JoinTenantGroup(TenantA.ToString()));

        await groups
            .DidNotReceive()
            .AddToGroupAsync(
                "connection-1",
                HubGroupNames.ForTenant(TenantA),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task JoinTenantGroup_AllowsProtectedSystemUserWithAuditPermissionAcrossTenants()
    {
        var user = Substitute.For<ICurrentUser>();
        user.HasPermission("audit.view").Returns(true);
        user.IsSystemProtectedUser.Returns(true);
        user.TenantId.Returns((Guid?)null);
        user.CanAccessTenant(TenantA).Returns(true);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("audit.view", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>(null));
        var groups = CreateGroups();
        var hub = CreateHub(user, dataScope, groups);

        await hub.JoinTenantGroup(TenantA.ToString());

        await groups
            .Received(1)
            .AddToGroupAsync(
                "connection-1",
                HubGroupNames.ForTenant(TenantA),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task JoinTenantGroup_RejectsMalformedTenantId()
    {
        var user = Substitute.For<ICurrentUser>();
        var groups = CreateGroups();
        var hub = CreateHub(user, Substitute.For<IDataScopeService>(), groups);

        await Assert.ThrowsAsync<HubException>(() => hub.JoinTenantGroup("not-a-guid"));

        await groups
            .DidNotReceive()
            .AddToGroupAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task JoinTenantGroup_RejectsAuthenticatedNonUserEvenWithTenantPermission()
    {
        var user = Substitute.For<ICurrentUser>();
        user.IsOperationalUser.Returns(false);
        user.HasPermission("audit.view").Returns(true);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("audit.view", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>(new[] { TenantA }));
        var groups = CreateGroups();
        var hub = CreateHub(user, dataScope, groups, isOperationalUser: false);

        await Assert.ThrowsAsync<HubException>(() => hub.JoinTenantGroup(TenantA.ToString()));

        await dataScope
            .DidNotReceive()
            .GetAccessibleTenantIdsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
        await groups
            .DidNotReceive()
            .AddToGroupAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LeaveTenantGroup_UsesTheSameTenantScopeCheck()
    {
        var user = Substitute.For<ICurrentUser>();
        var groups = CreateGroups();
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("audit.view", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>(Array.Empty<Guid>()));
        var hub = CreateHub(user, dataScope, groups);

        await Assert.ThrowsAsync<HubException>(() => hub.LeaveTenantGroup(TenantA.ToString()));

        await groups
            .DidNotReceive()
            .RemoveFromGroupAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task JoinGlobalGroup_RequiresProtectedSystemUserAndAuditPermission()
    {
        var ordinaryUser = Substitute.For<ICurrentUser>();
        ordinaryUser.IsSystemProtectedUser.Returns(false);
        ordinaryUser.HasPermissionForTenant("audit.view", null).Returns(false);
        var groups = CreateGroups();
        var hub = CreateHub(ordinaryUser, Substitute.For<IDataScopeService>(), groups);

        await Assert.ThrowsAsync<HubException>(() => hub.JoinGlobalGroup());
        await groups
            .DidNotReceive()
            .AddToGroupAsync("connection-1", HubGroupNames.Global, Arg.Any<CancellationToken>());

        var protectedUser = Substitute.For<ICurrentUser>();
        protectedUser.IsSystemProtectedUser.Returns(true);
        protectedUser.HasPermissionForTenant("audit.view", null).Returns(true);
        hub = CreateHub(protectedUser, Substitute.For<IDataScopeService>(), groups);

        await hub.JoinGlobalGroup();

        await groups
            .Received(1)
            .AddToGroupAsync("connection-1", HubGroupNames.Global, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task JoinGlobalGroup_RejectsStaleAuthorizationAfterMembershipWasAdded()
    {
        var user = Substitute.For<ICurrentUser>();
        var userId = Guid.NewGuid();
        user.IsOperationalUser.Returns(true);
        user.Id.Returns(userId);
        user.IsSystemProtectedUser.Returns(true);
        var groups = CreateGroups();
        var subscriptions = new AuditHubSubscriptionRegistry(
            CreateHubContext(groups),
            Substitute.For<ILogger<AuditHubSubscriptionRegistry>>()
        );
        user.HasPermissionForTenant("audit.view", null)
            .Returns(_ =>
            {
                subscriptions.RequestUserRevocation(userId);
                return true;
            });
        var hub = new AuditHub(
            Substitute.For<ILogger<AuditHub>>(),
            user,
            Substitute.For<IDataScopeService>(),
            subscriptions
        )
        {
            Groups = groups,
            Context = Substitute.For<HubCallerContext>(),
        };
        hub.Context.ConnectionId.Returns("connection-1");

        await Assert.ThrowsAsync<HubException>(() => hub.JoinGlobalGroup());

        await groups
            .Received(1)
            .AddToGroupAsync("connection-1", HubGroupNames.Global, Arg.Any<CancellationToken>());
        await groups
            .Received(1)
            .RemoveFromGroupAsync(
                "connection-1",
                HubGroupNames.Global,
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public void HubAndGroupMethodsRetainAuthenticationAndPermissionPolicies()
    {
        typeof(AuditHub).GetCustomAttribute<AuthorizeAttribute>().Should().NotBeNull();
        typeof(AuditHub)
            .GetMethod(nameof(AuditHub.JoinTenantGroup))!
            .GetCustomAttribute<PermissionRequiredAttribute>()!
            .Permission.Should()
            .Be("audit.view");
        typeof(AuditHub)
            .GetMethod(nameof(AuditHub.LeaveTenantGroup))!
            .GetCustomAttribute<PermissionRequiredAttribute>()!
            .Permission.Should()
            .Be("audit.view");
        typeof(AuditHub)
            .GetMethod(nameof(AuditHub.JoinGlobalGroup))!
            .GetCustomAttribute<PlatformUserOnlyAttribute>()
            .Should()
            .NotBeNull();
        typeof(AuditHub)
            .GetMethod(nameof(AuditHub.LeaveGlobalGroup))!
            .GetCustomAttribute<PlatformUserOnlyAttribute>()
            .Should()
            .NotBeNull();
    }

    [Fact]
    public async Task AuthorizationPolicies_RejectAnonymousAndTenantScopedGlobalAccess()
    {
        var permissionCache = Substitute.For<IUserPermissionCache>();
        permissionCache.GetIsSystemProtectedUserAsync(Arg.Any<Guid>()).Returns(false);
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
        var anonymous = new System.Security.Claims.ClaimsPrincipal(
            new System.Security.Claims.ClaimsIdentity()
        );
        var tenantUser = new System.Security.Claims.ClaimsPrincipal(
            new System.Security.Claims.ClaimsIdentity(
                new[]
                {
                    new System.Security.Claims.Claim("principal_type", "user"),
                    new System.Security.Claims.Claim("operational_user", "true"),
                    new System.Security.Claims.Claim("tenantId", TenantA.ToString()),
                },
                "Bearer"
            )
        );

        (await authorization.AuthorizeAsync(anonymous, null, "PlatformUserPolicy"))
            .Succeeded.Should()
            .BeFalse();
        (await authorization.AuthorizeAsync(tenantUser, null, "PlatformUserPolicy"))
            .Succeeded.Should()
            .BeFalse();
        (await authorization.AuthorizeAsync(tenantUser, null, "Permission:audit.view"))
            .Succeeded.Should()
            .BeFalse();
    }

    private static IGroupManager CreateGroups()
    {
        var groups = Substitute.For<IGroupManager>();
        groups
            .AddToGroupAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        groups
            .RemoveFromGroupAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.CompletedTask);
        return groups;
    }

    private static IHubContext<AuditHub, IAuditHubClient> CreateHubContext(IGroupManager groups)
    {
        var hubContext = Substitute.For<IHubContext<AuditHub, IAuditHubClient>>();
        hubContext.Groups.Returns(groups);
        return hubContext;
    }

    private static AuditHub CreateHub(
        ICurrentUser currentUser,
        IDataScopeService dataScopeService,
        IGroupManager groups,
        bool isOperationalUser = true
    )
    {
        currentUser.IsOperationalUser.Returns(isOperationalUser);
        currentUser.Id.Returns(Guid.NewGuid());
        var subscriptions = new AuditHubSubscriptionRegistry(
            CreateHubContext(groups),
            Substitute.For<ILogger<AuditHubSubscriptionRegistry>>()
        );
        var hub = new AuditHub(
            Substitute.For<ILogger<AuditHub>>(),
            currentUser,
            dataScopeService,
            subscriptions
        )
        {
            Groups = groups,
            Context = Substitute.For<HubCallerContext>(),
        };
        hub.Context.ConnectionId.Returns("connection-1");
        return hub;
    }
}
