using Core.Application.Abstractions;
using Core.Application.Events;
using AwesomeAssertions;
using Identity.Application.Events;
using Identity.Domain.Events;
using NSubstitute;

namespace Identity.Application.Tests;

public sealed class DeviceRevokedEventHandlerTests
{
    private readonly IAccountRevocationCache _revocationCache = Substitute.For<IAccountRevocationCache>();
    private readonly DeviceRevokedEventHandler _handler;

    public DeviceRevokedEventHandlerTests()
    {
        _handler = new DeviceRevokedEventHandler(_revocationCache);
    }

    [Fact]
    public async Task Handle_ShouldMarkTheAdmin_WhenTheDeviceBelongsToAnAdmin()
    {
        var adminId = Guid.NewGuid();
        var @event = new DeviceRevokedEvent(Guid.NewGuid(), adminId, null);

        await _handler.Handle(new DomainEventNotification<DeviceRevokedEvent>(@event), CancellationToken.None);

        _revocationCache.Received(1).MarkRevoked(adminId);
    }

    [Fact]
    public async Task Handle_ShouldMarkTheUser_WhenTheDeviceBelongsToAUser()
    {
        var userId = Guid.NewGuid();
        var @event = new DeviceRevokedEvent(Guid.NewGuid(), null, userId);

        await _handler.Handle(new DomainEventNotification<DeviceRevokedEvent>(@event), CancellationToken.None);

        _revocationCache.Received(1).MarkRevoked(userId);
    }

    [Fact]
    public async Task Handle_ShouldNotThrow_WhenNeitherAdminNorUserIsSet()
    {
        var @event = new DeviceRevokedEvent(Guid.NewGuid(), null, null);

        var act = async () => await _handler.Handle(
            new DomainEventNotification<DeviceRevokedEvent>(@event), CancellationToken.None);

        await act.Should().NotThrowAsync();
        _revocationCache.DidNotReceiveWithAnyArgs().MarkRevoked(default);
    }
}
