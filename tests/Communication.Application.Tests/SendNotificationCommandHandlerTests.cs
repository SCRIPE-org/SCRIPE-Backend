using System;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Features.Notification.Commands;
using Core.Application.Localization;
using Core.Domain.Enums;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace Communication.Application.Tests;

/// <summary>
/// SendNotificationCommand tenant scope must be authorized through ICurrentUser's existing
/// PBAC policy. Tenantless non-protected callers cannot select an arbitrary tenant or issue a
/// platform-wide broadcast.
/// </summary>
public sealed class SendNotificationCommandHandlerTests
{
    private readonly INotificationService _notificationService =
        Substitute.For<INotificationService>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly ILogger<SendNotificationCommandHandler> _logger = Substitute.For<
        ILogger<SendNotificationCommandHandler>
    >();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();

    private SendNotificationCommandHandler CreateHandler() =>
        new(_notificationService, _localizer, _logger, _currentUser);

    [Fact]
    public async Task Handle_ClampsTenantId_ToCallersOwnTenant_ForTenantScopedCaller()
    {
        var ownTenantId = Guid.NewGuid();
        var someoneElsesTenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(ownTenantId);
        _currentUser.EffectiveTenantId.Returns(ownTenantId);
        _currentUser.HasPermissionForTenant("notifications.create", ownTenantId).Returns(true);

        var command = new SendNotificationCommand(
            "Title",
            "Body",
            NotificationTarget.Tenant,
            UserId: null,
            TenantId: someoneElsesTenantId // attacker-supplied, must be ignored
        );

        await CreateHandler().Handle(command, CancellationToken.None);

        await _notificationService
            .Received(1)
            .SendAsync(
                "Title",
                "Body",
                NotificationType.Info,
                NotificationTarget.Tenant,
                null,
                ownTenantId, // clamped, never the client-supplied tenant
                NotificationCategory.General,
                null,
                null,
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_PassesThroughExplicitTenantId_ForProtectedSystemAdmin()
    {
        _currentUser.IsSystemProtectedAdmin.Returns(true);
        _currentUser.TenantId.Returns((Guid?)null);
        var targetTenantId = Guid.NewGuid();

        var command = new SendNotificationCommand(
            "Title",
            "Body",
            NotificationTarget.Tenant,
            UserId: null,
            TenantId: targetTenantId
        );

        await CreateHandler().Handle(command, CancellationToken.None);

        await _notificationService
            .Received(1)
            .SendAsync(
                "Title",
                "Body",
                NotificationType.Info,
                NotificationTarget.Tenant,
                null,
                targetTenantId, // protected system admin may target any tenant
                NotificationCategory.General,
                null,
                null,
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_RejectsExplicitTenant_ForTenantlessNonProtectedCallerWithoutTenantAccess()
    {
        var targetTenantId = Guid.NewGuid();
        _currentUser.IsSystemProtectedAdmin.Returns(false);
        _currentUser.EffectiveTenantId.Returns((Guid?)null);
        _currentUser.HasPermissionForTenant("notifications.create", targetTenantId).Returns(false);

        var command = new SendNotificationCommand(
            "Title",
            "Body",
            NotificationTarget.Tenant,
            UserId: null,
            TenantId: targetTenantId
        );

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        await _notificationService
            .DidNotReceive()
            .SendAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<NotificationType>(),
                Arg.Any<NotificationTarget>(),
                Arg.Any<Guid?>(),
                Arg.Any<Guid?>(),
                Arg.Any<NotificationCategory>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_RejectsGlobalBroadcast_ForTenantlessNonProtectedCaller()
    {
        _currentUser.IsSystemProtectedAdmin.Returns(false);
        _currentUser.EffectiveTenantId.Returns((Guid?)null);

        var command = new SendNotificationCommand(
            "Title",
            "Body",
            NotificationTarget.Broadcast,
            UserId: null,
            TenantId: null
        );

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        await _notificationService
            .DidNotReceive()
            .SendAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<NotificationType>(),
                Arg.Any<NotificationTarget>(),
                Arg.Any<Guid?>(),
                Arg.Any<Guid?>(),
                Arg.Any<NotificationCategory>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_AllowsGlobalBroadcast_ForProtectedSystemAdmin()
    {
        _currentUser.IsSystemProtectedAdmin.Returns(true);
        _currentUser.EffectiveTenantId.Returns((Guid?)null);

        var command = new SendNotificationCommand(
            "Title",
            "Body",
            NotificationTarget.Broadcast,
            UserId: null,
            TenantId: null
        );

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _notificationService
            .Received(1)
            .SendAsync(
                "Title",
                "Body",
                NotificationType.Info,
                NotificationTarget.Broadcast,
                null,
                null,
                NotificationCategory.General,
                null,
                null,
                Arg.Any<CancellationToken>()
            );
    }
}
