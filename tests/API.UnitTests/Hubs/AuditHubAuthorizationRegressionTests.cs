using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Constants;
using Core.Infrastructure.Hubs;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace API.UnitTests.Hubs;

/// <summary>
/// Regression coverage for authorization checks enforced inside AuditHub methods.
/// These checks remain necessary even when endpoint policies are also configured.
/// </summary>
public sealed class AuditHubAuthorizationRegressionTests
{
    private static readonly Guid TenantA = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid TenantB = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    public async Task JoinTenantGroup_AllowsOrdinaryTenantAdminWithinFiniteScope()
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermission("audit.view").Returns(true);
        currentUser.CanAccessTenant(TenantA).Returns(true);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("audit.view", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>(new[] { TenantA }));
        var groups = CreateGroups();
        var hub = CreateHub(currentUser, dataScope, groups);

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
    public async Task JoinTenantGroup_RejectsCrossTenantRequestOutsideFiniteScope()
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermission("audit.view").Returns(true);
        currentUser.CanAccessTenant(TenantA).Returns(true);
        currentUser.CanAccessTenant(TenantB).Returns(true);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("audit.view", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>(new[] { TenantA }));
        var groups = CreateGroups();
        var hub = CreateHub(currentUser, dataScope, groups);

        await Assert.ThrowsAsync<HubException>(() => hub.JoinTenantGroup(TenantB.ToString()));

        await groups
            .DidNotReceive()
            .AddToGroupAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task JoinTenantGroup_RejectsNonAdminPrincipal()
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermission("audit.view").Returns(true);
        var dataScope = Substitute.For<IDataScopeService>();
        var groups = CreateGroups();
        var hub = CreateHub(currentUser, dataScope, groups);
        currentUser.IsAdmin.Returns(false);

        await Assert.ThrowsAsync<HubException>(() => hub.JoinTenantGroup(TenantA.ToString()));

        await dataScope
            .DidNotReceive()
            .GetAccessibleTenantIdsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
        await groups
            .DidNotReceive()
            .AddToGroupAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task JoinTenantGroup_RejectsPrincipalWithoutAuditPermissionEvenWhenScopeIsUnrestricted()
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermission("audit.view").Returns(false);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("audit.view", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>(null));
        var groups = CreateGroups();
        var hub = CreateHub(currentUser, dataScope, groups);

        await Assert.ThrowsAsync<HubException>(() => hub.JoinTenantGroup(TenantA.ToString()));

        await groups
            .DidNotReceive()
            .AddToGroupAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await dataScope
            .DidNotReceive()
            .GetAccessibleTenantIdsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task JoinTenantGroup_RejectsTenantlessNonProtectedAdminWithoutTenantAccess()
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermission("audit.view").Returns(true);
        currentUser.IsSystemProtectedAdmin.Returns(false);
        currentUser.TenantId.Returns((Guid?)null);
        currentUser.ClaimTenantId.Returns((Guid?)null);
        currentUser.CanAccessTenant(TenantA).Returns(false);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("audit.view", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>(null));
        var groups = CreateGroups();
        var hub = CreateHub(currentUser, dataScope, groups);

        await Assert.ThrowsAsync<HubException>(() => hub.JoinTenantGroup(TenantA.ToString()));

        await groups
            .DidNotReceive()
            .AddToGroupAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task JoinTenantGroup_RejectsTargetInPermissionScopeWhenTenantAccessPolicyDeniesIt()
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermission("audit.view").Returns(true);
        currentUser.CanAccessTenant(TenantA).Returns(false);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("audit.view", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>(new[] { TenantA }));
        var groups = CreateGroups();
        var hub = CreateHub(currentUser, dataScope, groups);

        await Assert.ThrowsAsync<HubException>(() => hub.JoinTenantGroup(TenantA.ToString()));

        await groups
            .DidNotReceive()
            .AddToGroupAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task JoinTenantGroup_AllowsTargetWithTenantAccessUnderUnrestrictedPermissionScope()
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermission("audit.view").Returns(true);
        currentUser.CanAccessTenant(TenantA).Returns(true);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("audit.view", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>(null));
        var groups = CreateGroups();
        var hub = CreateHub(currentUser, dataScope, groups);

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
    public async Task JoinTenantGroup_RejectsProtectedAdminWithoutTenantContext()
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermission("audit.view").Returns(true);
        currentUser.IsSystemProtectedAdmin.Returns(true);
        currentUser.ContextTenantId.Returns((Guid?)null);
        currentUser.CanAccessTenant(TenantA).Returns(false);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("audit.view", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>(null));
        var groups = CreateGroups();
        var hub = CreateHub(currentUser, dataScope, groups);

        await Assert.ThrowsAsync<HubException>(() => hub.JoinTenantGroup(TenantA.ToString()));

        await groups
            .DidNotReceive()
            .AddToGroupAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task JoinGlobalGroup_RejectsProtectedAdminWithoutGlobalAuditPermission()
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsSystemProtectedAdmin.Returns(true);
        currentUser.HasPermissionForTenant("audit.view", null).Returns(false);
        var groups = CreateGroups();
        var hub = CreateHub(currentUser, Substitute.For<IDataScopeService>(), groups);

        await Assert.ThrowsAsync<HubException>(() => hub.JoinGlobalGroup());

        await groups
            .DidNotReceive()
            .AddToGroupAsync(Arg.Any<string>(), HubGroupNames.Global, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task JoinGlobalGroup_AllowsProtectedAdminWithGlobalAuditPermission()
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsSystemProtectedAdmin.Returns(true);
        currentUser.HasPermissionForTenant("audit.view", null).Returns(true);
        var groups = CreateGroups();
        var hub = CreateHub(currentUser, Substitute.For<IDataScopeService>(), groups);

        await hub.JoinGlobalGroup();

        await groups
            .Received(1)
            .AddToGroupAsync("connection-1", HubGroupNames.Global, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task LeaveGlobalGroup_RejectsPrincipalMissingEitherGlobalAuthorization(
        bool isProtectedAdmin,
        bool hasGlobalAuditPermission
    )
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsSystemProtectedAdmin.Returns(isProtectedAdmin);
        currentUser.HasPermissionForTenant("audit.view", null).Returns(hasGlobalAuditPermission);
        var groups = CreateGroups();
        var hub = CreateHub(currentUser, Substitute.For<IDataScopeService>(), groups);

        await Assert.ThrowsAsync<HubException>(() => hub.LeaveGlobalGroup());

        await groups
            .DidNotReceive()
            .RemoveFromGroupAsync(
                Arg.Any<string>(),
                HubGroupNames.Global,
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task LeaveGlobalGroup_RemovesMembershipForProtectedAdminWithGlobalAuditPermission()
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsSystemProtectedAdmin.Returns(true);
        currentUser.HasPermissionForTenant("audit.view", null).Returns(true);
        var groups = CreateGroups();
        var hub = CreateHub(currentUser, Substitute.For<IDataScopeService>(), groups);

        await hub.LeaveGlobalGroup();

        await groups
            .Received(1)
            .RemoveFromGroupAsync(
                "connection-1",
                HubGroupNames.Global,
                Arg.Any<CancellationToken>()
            );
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

    private static AuditHub CreateHub(
        ICurrentUser currentUser,
        IDataScopeService dataScopeService,
        IGroupManager groups
    )
    {
        currentUser.IsAdmin.Returns(true);
        currentUser.Id.Returns(Guid.NewGuid());
        var hubContext = Substitute.For<IHubContext<AuditHub, IAuditHubClient>>();
        hubContext.Groups.Returns(groups);
        var subscriptions = new AuditHubSubscriptionRegistry(
            hubContext,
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
