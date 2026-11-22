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
    public void AdminPermissionCacheInvalidation_RequestsHubRevocation()
    {
        var subscriptions = Substitute.For<IAuditHubSubscriptionRegistry>();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        using var services = new ServiceCollection().BuildServiceProvider();
        var permissionCache = new AdminPermissionCache(
            cache,
            services,
            Substitute.For<ILogger<AdminPermissionCache>>(),
            subscriptions
        );
        var adminId = Guid.NewGuid();

        permissionCache.InvalidateAdmin(adminId);
        permissionCache.InvalidateAll();

        subscriptions.Received(1).RequestAdminRevocation(adminId);
        subscriptions.Received(1).RequestAllRevocation();
    }

    [Fact]
    public async Task AdminPermissionInvalidation_RemovesAllExistingGroupsForThatAdmin()
    {
        var groups = Substitute.For<IGroupManager>();
        var hubContext = CreateHubContext(groups);
        var registry = new AuditHubSubscriptionRegistry(
            hubContext,
            Substitute.For<ILogger<AuditHubSubscriptionRegistry>>()
        );
        var adminId = Guid.NewGuid();
        var revision = registry.CaptureAuthorizationRevision(adminId);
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
                    adminId,
                    "connection-a",
                    tenantGroup,
                    revision
                )
            )
                .Should()
                .BeTrue();
            (
                await registry.TryAddAuthorizedSubscriptionAsync(
                    adminId,
                    "connection-a",
                    HubGroupNames.Global,
                    revision
                )
            )
                .Should()
                .BeTrue();

            registry.RequestAdminRevocation(adminId);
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
    public async Task GlobalPermissionInvalidation_RemovesGroupsForEveryAdmin()
    {
        var groups = Substitute.For<IGroupManager>();
        var hubContext = CreateHubContext(groups);
        var registry = new AuditHubSubscriptionRegistry(
            hubContext,
            Substitute.For<ILogger<AuditHubSubscriptionRegistry>>()
        );
        var adminA = Guid.NewGuid();
        var adminB = Guid.NewGuid();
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
                    adminA,
                    "connection-a",
                    HubGroupNames.Global,
                    registry.CaptureAuthorizationRevision(adminA)
                )
            )
                .Should()
                .BeTrue();
            (
                await registry.TryAddAuthorizedSubscriptionAsync(
                    adminB,
                    "connection-b",
                    HubGroupNames.ForTenant(Guid.NewGuid()),
                    registry.CaptureAuthorizationRevision(adminB)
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
    public async Task BatchedGlobalAndAdminInvalidations_RemoveSubscriptionsStaleInEitherRevision()
    {
        var groups = Substitute.For<IGroupManager>();
        var registry = new AuditHubSubscriptionRegistry(
            CreateHubContext(groups),
            Substitute.For<ILogger<AuditHubSubscriptionRegistry>>()
        );
        var adminA = Guid.NewGuid();
        var adminB = Guid.NewGuid();
        var oldGlobalGroup = HubGroupNames.Global;
        var adminGroup = HubGroupNames.ForTenant(Guid.NewGuid());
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
                adminA,
                "connection-a",
                oldGlobalGroup,
                registry.CaptureAuthorizationRevision(adminA)
            )
        )
            .Should()
            .BeTrue();

        registry.RequestAllRevocation();
        var afterGlobalInvalidation = registry.CaptureAuthorizationRevision(adminB);
        (
            await registry.TryAddAuthorizedSubscriptionAsync(
                adminB,
                "connection-b",
                adminGroup,
                afterGlobalInvalidation
            )
        )
            .Should()
            .BeTrue();
        registry.RequestAdminRevocation(adminB);

        await registry.StartAsync(CancellationToken.None);
        try
        {
            await removed.Task.WaitAsync(TimeSpan.FromSeconds(5));

            await groups
                .Received(1)
                .RemoveFromGroupAsync("connection-a", oldGlobalGroup, Arg.Any<CancellationToken>());
            await groups
                .Received(1)
                .RemoveFromGroupAsync("connection-b", adminGroup, Arg.Any<CancellationToken>());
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
        var adminId = Guid.NewGuid();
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
                adminId,
                "connection-a",
                tenantGroup,
                registry.CaptureAuthorizationRevision(adminId),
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
        var adminId = Guid.NewGuid();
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

        var revision = registry.CaptureAuthorizationRevision(adminId);
        (
            await registry.TryAddAuthorizedSubscriptionAsync(
                adminId,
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
                adminId,
                connectionId,
                groupName,
                revision,
                DateTime.UtcNow.AddMinutes(1)
            );
            finishFirstRemoval.TrySetResult(true);

            (await rejoin.WaitAsync(TimeSpan.FromSeconds(5))).Should().BeTrue();
            await rejoined.Task.WaitAsync(TimeSpan.FromSeconds(5));
            registry.RequestAdminRevocation(adminId);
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
        var adminId = Guid.NewGuid();
        var staleRevision = registry.CaptureAuthorizationRevision(adminId);

        registry.RequestAdminRevocation(adminId);

        (
            await registry.TryAddAuthorizedSubscriptionAsync(
                adminId,
                "connection-a",
                HubGroupNames.Global,
                staleRevision
            )
        )
            .Should()
            .BeFalse();
        (
            await registry.TryAddAuthorizedSubscriptionAsync(
                adminId,
                "connection-a",
                HubGroupNames.Global,
                registry.CaptureAuthorizationRevision(adminId)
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
        var adminId = Guid.NewGuid();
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

        var staleRevision = registry.CaptureAuthorizationRevision(adminId);
        registry.RequestAdminRevocation(adminId);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            registry.TryAddAuthorizedSubscriptionAsync(
                adminId,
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
