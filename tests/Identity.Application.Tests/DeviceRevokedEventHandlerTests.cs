using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Events;
using Identity.Application.Events;
using Identity.Domain.Events;
using NSubstitute;

namespace Identity.Application.Tests;

public sealed class DeviceRevokedEventHandlerTests
{
    private readonly IAccountRevocationCache _revocationCache =
        Substitute.For<IAccountRevocationCache>();
    private readonly IAuditHubSubscriptionRegistry _auditHubSubscriptions =
        Substitute.For<IAuditHubSubscriptionRegistry>();
    private readonly DeviceRevokedEventHandler _handler;

    public DeviceRevokedEventHandlerTests()
    {
        _handler = new DeviceRevokedEventHandler(_revocationCache, _auditHubSubscriptions);
    }

    [Fact]
    public async Task Handle_ShouldMarkTheUser_WhenTheDeviceBelongsToAnUser()
    {
        var userId = Guid.NewGuid();
        var @event = new DeviceRevokedEvent(Guid.NewGuid(), userId, null);

        await _handler.Handle(
            new DomainEventNotification<DeviceRevokedEvent>(@event),
            CancellationToken.None
        );

        await _revocationCache.Received(1).MarkRevokedAsync(userId);
        _auditHubSubscriptions.Received(1).RequestUserRevocation(userId);
    }

    [Fact]
    public async Task Handle_ShouldRevokeUserAuditSubscriptions_WhenAccountCutoffCacheFails()
    {
        var userId = Guid.NewGuid();
        var @event = new DeviceRevokedEvent(Guid.NewGuid(), userId, null);
        _revocationCache
            .MarkRevokedAsync(userId, Arg.Any<CancellationToken>())
            .Returns(
                Task.FromException<DateTimeOffset>(
                    new InvalidOperationException("Cache unavailable")
                )
            );

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _handler.Handle(
                new DomainEventNotification<DeviceRevokedEvent>(@event),
                CancellationToken.None
            )
        );

        _auditHubSubscriptions.Received(1).RequestUserRevocation(userId);
    }

    [Fact]
    public async Task Handle_ShouldMarkTheUser_WhenTheDeviceBelongsToAUser()
    {
        var customerAccountId = Guid.NewGuid();
        var @event = new DeviceRevokedEvent(Guid.NewGuid(), null, customerAccountId);

        await _handler.Handle(
            new DomainEventNotification<DeviceRevokedEvent>(@event),
            CancellationToken.None
        );

        await _revocationCache.Received(1).MarkRevokedAsync(customerAccountId);
        _auditHubSubscriptions.DidNotReceiveWithAnyArgs().RequestUserRevocation(default);
    }

    [Fact]
    public async Task Handle_ShouldNotThrow_WhenNeitherUserNorUserIsSet()
    {
        var @event = new DeviceRevokedEvent(Guid.NewGuid(), null, null);

        var act = async () =>
            await _handler.Handle(
                new DomainEventNotification<DeviceRevokedEvent>(@event),
                CancellationToken.None
            );

        await act.Should().NotThrowAsync();
        await _revocationCache.DidNotReceiveWithAnyArgs().MarkRevokedAsync(default);
        _auditHubSubscriptions.DidNotReceiveWithAnyArgs().RequestUserRevocation(default);
    }
}
