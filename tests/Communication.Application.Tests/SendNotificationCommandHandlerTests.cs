using System;
using System.Threading;
using System.Threading.Tasks;
using Core.Application.Abstractions;
using Core.Application.Features.Notification.Commands;
using Core.Application.Localization;
using Core.Domain.Enums;
using Microsoft.Extensions.Logging;
using NSubstitute;
using AwesomeAssertions;
using Xunit;

namespace Communication.Application.Tests;

/// <summary>
/// SendNotificationCommand.TenantId used to be trusted verbatim from the client with zero
/// ownership check — any caller holding notifications.create could target or stamp an
/// arbitrary tenant's id. The handler now clamps TenantId to the caller's own tenant for
/// ordinary tenant-scoped callers, and only lets a platform-level caller (no TenantId of
/// their own) pass an explicit target through — needed for "platform admin broadcasts to
/// tenant X".
/// </summary>
public sealed class SendNotificationCommandHandlerTests
{
    private readonly INotificationService _notificationService = Substitute.For<INotificationService>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly ILogger<SendNotificationCommandHandler> _logger = Substitute.For<ILogger<SendNotificationCommandHandler>>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();

    private SendNotificationCommandHandler CreateHandler() =>
        new(_notificationService, _localizer, _logger, _currentUser);

    [Fact]
    public async Task Handle_ClampsTenantId_ToCallersOwnTenant_ForTenantScopedCaller()
    {
        var ownTenantId = Guid.NewGuid();
        var someoneElsesTenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(ownTenantId);

        var command = new SendNotificationCommand(
            "Title",
            "Body",
            NotificationTarget.Tenant,
            UserId: null,
            TenantId: someoneElsesTenantId // attacker-supplied, must be ignored
        );

        await CreateHandler().Handle(command, CancellationToken.None);

        await _notificationService.Received(1).SendAsync(
            "Title",
            "Body",
            NotificationType.Info,
            NotificationTarget.Tenant,
            null,
            ownTenantId, // clamped, never the client-supplied tenant
            NotificationCategory.General,
            null,
            null,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_PassesThroughExplicitTenantId_ForPlatformLevelCaller()
    {
        _currentUser.TenantId.Returns((Guid?)null); // platform-level admin
        var targetTenantId = Guid.NewGuid();

        var command = new SendNotificationCommand(
            "Title",
            "Body",
            NotificationTarget.Tenant,
            UserId: null,
            TenantId: targetTenantId
        );

        await CreateHandler().Handle(command, CancellationToken.None);

        await _notificationService.Received(1).SendAsync(
            "Title",
            "Body",
            NotificationType.Info,
            NotificationTarget.Tenant,
            null,
            targetTenantId, // platform-level callers may explicitly target any tenant
            NotificationCategory.General,
            null,
            null,
            Arg.Any<CancellationToken>());
    }
}
