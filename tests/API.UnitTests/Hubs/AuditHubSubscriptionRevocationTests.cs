using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Constants;
using Core.Infrastructure.Hubs;
using Identity.Infrastructure.Services;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace API.UnitTests.Hubs;

public sealed class AuditHubSubscriptionRevocationTests
{
    [Fact]
    public void UserPermissionCacheInvalidation_RequestsHubRevocation()
    {
        var subscriptions = Substitute.For<IAuditHubSubscriptionRegistry>();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        using var services = new ServiceCollection().BuildServiceProvider();
        var permissionCache = new UserPermissionCache(
            cache,
            services,
            Substitute.For<ILogger<UserPermissionCache>>(),
            subscriptions
        );
        var userId = Guid.NewGuid();

        permissionCache.InvalidateUser(userId);
        permissionCache.InvalidateAll();

        subscriptions.Received(1).RequestUserRevocation(userId);
        subscriptions.Received(1).RequestAllRevocation();
    }

    [Fact]
    public async Task UserPermissionInvalidation_RemovesAllExistingGroupsForThatUser()
    {
        var groups = Substitute.For<IGroupManager>();
        var hubContext = CreateHubContext(groups);
        var registry = new AuditHubSubscriptionRegistry(
            hubContext,
            Substitute.For<ILogger<AuditHubSubscriptionRegistry>>()
        );
        var userId = Guid.NewGuid();
        var revision = registry.CaptureAuthorizationRevision(userId);
        var tenantGroup = HubGroupNames.ForTenant(Guid.NewGuid());
        var removed = NewCompletionSource();
        var removalCount = 0;

        groups
            .RemoveFromGroupAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(_ =>
            {
                if (Interlocked.Increment(ref removalCount) == 2)
                {
                    removed.TrySetResult(true);
                }

                return Task.CompletedTask;
            });

        await registry.StartAsync(CancellationToken.None);
        try
        {
            (
                await registry.TryAddAuthorizedSubscriptionAsync(
                    userId,
                    "connection-a",
                    tenantGroup,
                    revision
                )
            )
                .Should()
                .BeTrue();
            (
                await registry.TryAddAuthorizedSubscriptionAsync(
                    userId,
                    "connection-a",
                    HubGroupNames.Global,
                    revision
                )
            )
                .Should()
                .BeTrue();

            registry.RequestUserRevocation(userId);
            await removed.Task.WaitAsync(TimeSpan.FromSeconds(5));

            await groups
                .Received(1)
                .RemoveFromGroupAsync("connection-a", tenantGroup, Arg.Any<CancellationToken>());
            await groups
                .Received(1)
                .RemoveFromGroupAsync(
                    "connection-a",
                    HubGroupNames.Global,
                    Arg.Any<CancellationToken>()
                );
        }
        finally
        {
            await registry.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task GlobalPermissionInvalidation_RemovesGroupsForEveryUser()
    {
        var groups = Substitute.For<IGroupManager>();
        var hubContext = CreateHubContext(groups);
        var registry = new AuditHubSubscriptionRegistry(
            hubContext,
            Substitute.For<ILogger<AuditHubSubscriptionRegistry>>()
        );
        var userA = Guid.NewGuid();
        var userB = Guid.NewGuid();
        var removed = NewCompletionSource();
        var removalCount = 0;

        groups
            .RemoveFromGroupAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(_ =>
            {
                if (Interlocked.Increment(ref removalCount) == 2)
                {
                    removed.TrySetResult(true);
                }

                return Task.CompletedTask;
            });

        await registry.StartAsync(CancellationToken.None);
        try
        {
            (
                await registry.TryAddAuthorizedSubscriptionAsync(
                    userA,
                    "connection-a",
                    HubGroupNames.Global,
                    registry.CaptureAuthorizationRevision(userA)
                )
            )
                .Should()
                .BeTrue();
            (
                await registry.TryAddAuthorizedSubscriptionAsync(
                    userB,
                    "connection-b",
                    HubGroupNames.ForTenant(Guid.NewGuid()),
                    registry.CaptureAuthorizationRevision(userB)
                )
            )
                .Should()
                .BeTrue();

            registry.RequestAllRevocation();
            await removed.Task.WaitAsync(TimeSpan.FromSeconds(5));

            await groups
                .Received(1)
                .RemoveFromGroupAsync(
                    "connection-a",
                    HubGroupNames.Global,
                    Arg.Any<CancellationToken>()
                );
            await groups
                .Received(1)
                .RemoveFromGroupAsync(
                    "connection-b",
                    Arg.Any<string>(),
                    Arg.Any<CancellationToken>()
                );
        }
        finally
        {
            await registry.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task BatchedGlobalAndUserInvalidations_RemoveSubscriptionsStaleInEitherRevision()
    {
        var groups = Substitute.For<IGroupManager>();
        var registry = new AuditHubSubscriptionRegistry(
            CreateHubContext(groups),
            Substitute.For<ILogger<AuditHubSubscriptionRegistry>>()
        );
        var userA = Guid.NewGuid();
        var userB = Guid.NewGuid();
        var oldGlobalGroup = HubGroupNames.Global;
        var userGroup = HubGroupNames.ForTenant(Guid.NewGuid());
        var removed = NewCompletionSource();
        var removalCount = 0;

        groups
            .RemoveFromGroupAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(_ =>
            {
                if (Interlocked.Increment(ref removalCount) == 2)
                {
                    removed.TrySetResult(true);
                }

                return Task.CompletedTask;
            });

        (
            await registry.TryAddAuthorizedSubscriptionAsync(
                userA,
                "connection-a",
                oldGlobalGroup,
                registry.CaptureAuthorizationRevision(userA)
            )
        )
            .Should()
            .BeTrue();

        registry.RequestAllRevocation();
        var afterGlobalInvalidation = registry.CaptureAuthorizationRevision(userB);
        (
            await registry.TryAddAuthorizedSubscriptionAsync(
                userB,
                "connection-b",
                userGroup,
                afterGlobalInvalidation
            )
        )
            .Should()
            .BeTrue();
        registry.RequestUserRevocation(userB);

        await registry.StartAsync(CancellationToken.None);
        try
        {
            await removed.Task.WaitAsync(TimeSpan.FromSeconds(5));

            await groups
                .Received(1)
                .RemoveFromGroupAsync("connection-a", oldGlobalGroup, Arg.Any<CancellationToken>());
            await groups
                .Received(1)
                .RemoveFromGroupAsync("connection-b", userGroup, Arg.Any<CancellationToken>());
        }
        finally
        {
            await registry.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task ExpiredScopeGrant_RemovesItsExistingTenantSubscription()
    {
        var groups = Substitute.For<IGroupManager>();
        var registry = new AuditHubSubscriptionRegistry(
            CreateHubContext(groups),
            Substitute.For<ILogger<AuditHubSubscriptionRegistry>>()
        );
        var userId = Guid.NewGuid();
        var tenantGroup = HubGroupNames.ForTenant(Guid.NewGuid());
        var removed = NewCompletionSource();

        groups
            .RemoveFromGroupAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(_ =>
            {
                removed.TrySetResult(true);
                return Task.CompletedTask;
            });

        (
            await registry.TryAddAuthorizedSubscriptionAsync(
                userId,
                "connection-a",
                tenantGroup,
                registry.CaptureAuthorizationRevision(userId),
                DateTime.UtcNow.AddMilliseconds(200)
            )
        )
            .Should()
            .BeTrue();

        await registry.StartAsync(CancellationToken.None);
        try
        {
            await removed.Task.WaitAsync(TimeSpan.FromSeconds(5));

            await groups
                .Received(1)
                .RemoveFromGroupAsync("connection-a", tenantGroup, Arg.Any<CancellationToken>());
        }
        finally
        {
            await registry.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task RejoinDuringExpiryRemoval_WaitsForRemovalThenTracksNewMembership()
    {
        var groups = Substitute.For<IGroupManager>();
        var registry = new AuditHubSubscriptionRegistry(
            CreateHubContext(groups),
            Substitute.For<ILogger<AuditHubSubscriptionRegistry>>()
        );
        var userId = Guid.NewGuid();
        const string connectionId = "connection-a";
        var groupName = HubGroupNames.ForTenant(Guid.NewGuid());
        var firstRemovalStarted = NewCompletionSource();
        var finishFirstRemoval = NewCompletionSource();
        var rejoined = NewCompletionSource();
        var secondRemovalDone = NewCompletionSource();
        var removalCount = 0;
        var addCount = 0;

        groups
            .RemoveFromGroupAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(async _ =>
            {
                var call = Interlocked.Increment(ref removalCount);
                if (call == 1)
                {
                    firstRemovalStarted.TrySetResult(true);
                    await finishFirstRemoval.Task;
                }
                else if (call == 2)
                {
                    secondRemovalDone.TrySetResult(true);
                }

                return;
            });
        groups
            .AddToGroupAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                if (Interlocked.Increment(ref addCount) == 2)
                {
                    rejoined.TrySetResult(true);
                }

                return Task.CompletedTask;
            });

        var revision = registry.CaptureAuthorizationRevision(userId);
        (
            await registry.TryAddAuthorizedSubscriptionAsync(
                userId,
                connectionId,
                groupName,
                revision,
                DateTime.UtcNow.AddMilliseconds(200)
            )
        )
            .Should()
            .BeTrue();

        await registry.StartAsync(CancellationToken.None);
        try
        {
            await firstRemovalStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
            var rejoin = registry.TryAddAuthorizedSubscriptionAsync(
                userId,
                connectionId,
                groupName,
                revision,
                DateTime.UtcNow.AddMinutes(1)
            );
            finishFirstRemoval.TrySetResult(true);

            (await rejoin.WaitAsync(TimeSpan.FromSeconds(5))).Should().BeTrue();
            await rejoined.Task.WaitAsync(TimeSpan.FromSeconds(5));
            registry.RequestUserRevocation(userId);
            await secondRemovalDone.Task.WaitAsync(TimeSpan.FromSeconds(5));

            await groups
                .Received(2)
                .AddToGroupAsync(connectionId, groupName, Arg.Any<CancellationToken>());
            await groups
                .Received(2)
                .RemoveFromGroupAsync(connectionId, groupName, Arg.Any<CancellationToken>());
        }
        finally
        {
            finishFirstRemoval.TrySetResult(true);
            await registry.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task PermissionRevocationDuringJoin_RejectsTheStaleAuthorizationRevision()
    {
        var registry = new AuditHubSubscriptionRegistry(
            CreateHubContext(Substitute.For<IGroupManager>()),
            Substitute.For<ILogger<AuditHubSubscriptionRegistry>>()
        );
        var userId = Guid.NewGuid();
        var staleRevision = registry.CaptureAuthorizationRevision(userId);

        registry.RequestUserRevocation(userId);

        (
            await registry.TryAddAuthorizedSubscriptionAsync(
                userId,
                "connection-a",
                HubGroupNames.Global,
                staleRevision
            )
        )
            .Should()
            .BeFalse();
        (
            await registry.TryAddAuthorizedSubscriptionAsync(
                userId,
                "connection-a",
                HubGroupNames.Global,
                registry.CaptureAuthorizationRevision(userId)
            )
        )
            .Should()
            .BeTrue();
    }

    [Fact]
    public async Task RejectedJoin_WhenCleanupFails_RetriesTheGroupRemoval()
    {
        var groups = Substitute.For<IGroupManager>();
        var registry = new AuditHubSubscriptionRegistry(
            CreateHubContext(groups),
            Substitute.For<ILogger<AuditHubSubscriptionRegistry>>()
        );
        var userId = Guid.NewGuid();
        const string connectionId = "connection-a";
        var groupName = HubGroupNames.Global;
        var removalRetried = NewCompletionSource();
        var removalCount = 0;

        groups
            .RemoveFromGroupAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(_ =>
            {
                var call = Interlocked.Increment(ref removalCount);
                if (call == 1)
                {
                    throw new InvalidOperationException(
                        "Simulated transient SignalR cleanup failure."
                    );
                }

                removalRetried.TrySetResult(true);
                return Task.CompletedTask;
            });

        var staleRevision = registry.CaptureAuthorizationRevision(userId);
        registry.RequestUserRevocation(userId);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            registry.TryAddAuthorizedSubscriptionAsync(
                userId,
                connectionId,
                groupName,
                staleRevision
            )
        );

        await registry.StartAsync(CancellationToken.None);
        try
        {
            await removalRetried.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await groups
                .Received(2)
                .RemoveFromGroupAsync(connectionId, groupName, Arg.Any<CancellationToken>());
        }
        finally
        {
            await registry.StopAsync(CancellationToken.None);
        }
    }

    private static IHubContext<AuditHub, IAuditHubClient> CreateHubContext(IGroupManager groups)
    {
        var hubContext = Substitute.For<IHubContext<AuditHub, IAuditHubClient>>();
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
        hubContext.Groups.Returns(groups);
        return hubContext;
    }

    private static TaskCompletionSource<bool> NewCompletionSource() =>
        new(TaskCreationOptions.RunContinuationsAsynchronously);
}
