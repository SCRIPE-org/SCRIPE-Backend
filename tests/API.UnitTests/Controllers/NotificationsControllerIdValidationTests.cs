using API.Controllers;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Application.Features.Notification.Commands;
using Core.Application.Localization;
using Core.Domain.Enums;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;

namespace API.UnitTests.Controllers;

public sealed class NotificationsControllerIdValidationTests
{
    private readonly ISender _mediator = Substitute.For<ISender>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();

    private NotificationsController CreateController() =>
        new(_mediator, _currentUser, _idEncryption)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

    [Fact]
    public async Task SendNotification_RejectsInvalidEncryptedUserId_WithoutCoercingToNull()
    {
        _idEncryption.TryDecrypt("bad-user-token").Returns((Guid?)null);

        var result = await CreateController()
            .SendNotification(
                new SendNotificationRequest(
                    Title: "Hello",
                    Body: "World",
                    Target: NotificationTarget.User,
                    UserId: "bad-user-token",
                    TenantId: null
                )
            );

        result.Should().BeOfType<ObjectResult>();
        var obj = (ObjectResult)result;
        obj.StatusCode.Should().Be(StatusCodes.Status422UnprocessableEntity);
        await _mediator
            .DidNotReceive()
            .Send(Arg.Any<SendNotificationCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendNotification_RejectsInvalidOrRawTenantId_WithoutCoercingToNull()
    {
        var rawTenant = Guid.NewGuid().ToString();
        _idEncryption.TryDecrypt(rawTenant).Returns((Guid?)null);

        var result = await CreateController()
            .SendNotification(
                new SendNotificationRequest(
                    Title: "Hello",
                    Body: "World",
                    Target: NotificationTarget.Tenant,
                    UserId: null,
                    TenantId: rawTenant
                )
            );

        result.Should().BeOfType<ObjectResult>();
        var obj = (ObjectResult)result;
        obj.StatusCode.Should().Be(StatusCodes.Status422UnprocessableEntity);
        await _mediator
            .DidNotReceive()
            .Send(Arg.Any<SendNotificationCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendNotification_DecryptsEncryptedUserIdAndTenantId_BeforeDispatching()
    {
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        _idEncryption.TryDecrypt("enc-user").Returns(userId);
        _idEncryption.TryDecrypt("enc-tenant").Returns(tenantId);
        _mediator
            .Send(Arg.Any<SendNotificationCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        var result = await CreateController()
            .SendNotification(
                new SendNotificationRequest(
                    Title: "Hello",
                    Body: "World",
                    Target: NotificationTarget.User,
                    UserId: "enc-user",
                    TenantId: "enc-tenant"
                )
            );

        result.Should().BeOfType<NoContentResult>();
        await _mediator
            .Received(1)
            .Send(
                Arg.Is<SendNotificationCommand>(c => c.UserId == userId && c.TenantId == tenantId),
                Arg.Any<CancellationToken>()
            );
    }
}
