using System.Net;
using API.Controllers;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Features.Webhooks.Queries;
using Core.Domain.Abstractions;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using TestCommon.Authorization;

namespace AuthorizationGates.Tests;

/// <summary>
/// Authorization refusal coverage for flagship webhook dashboard summary and owner-options endpoints.
/// </summary>
public sealed class WebhookDashboardAuthorizationRefusalTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    [Fact]
    [AuthorizationRefusal(
        typeof(WebhookDashboardController),
        "Refuses GetOwnerOptions with 403 when caller lacks both webhooks.create and webhooks.update"
    )]
    public async Task GetOwnerOptions_WhenCallerLacksCreateAndUpdate_ShouldRefuseForbidden()
    {
        var mediator = Substitute.For<ISender>();
        var viewer = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions("webhooks.view");
        var controller = new WebhookDashboardController(mediator, viewer);

        var actionResult = await controller.GetOwnerOptions();

        actionResult
            .Should()
            .BeOfTypeAndWhich<ObjectResult>()
            .Subject.StatusCode.Should()
            .Be((int)HttpStatusCode.Forbidden);
        await mediator
            .DidNotReceive()
            .Send(Arg.Any<GetWebhookOwnerOptionsQuery>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(WebhookDashboardController),
        "Refuses GetOwnerOptions with 401 when caller has no tenant context"
    )]
    public async Task GetOwnerOptions_WhenCallerHasNoTenant_ShouldRefuseUnauthorized()
    {
        var mediator = Substitute.For<ISender>();
        var tenantless = FakeCurrentUser
            .Authenticated()
            .WithPermissions("webhooks.view", "webhooks.create");
        var controller = new WebhookDashboardController(mediator, tenantless);

        var actionResult = await controller.GetOwnerOptions();

        actionResult
            .Should()
            .BeOfTypeAndWhich<ObjectResult>()
            .Subject.StatusCode.Should()
            .Be((int)HttpStatusCode.Unauthorized);
        await mediator
            .DidNotReceive()
            .Send(Arg.Any<GetWebhookOwnerOptionsQuery>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetWebhookDashboardSummaryQueryHandler),
        "Refuses webhook dashboard summary for tenantless non-system callers"
    )]
    public async Task GetDashboardSummary_WhenCallerIsTenantlessNonSystem_ShouldRefuseForbidden()
    {
        var repo = Substitute.For<IWebhookRepository>();
        var idEncryption = Substitute.For<IIdEncryptionService>();
        var tenantless = FakeCurrentUser.Authenticated().WithPermissions("webhooks.view");
        var handler = new GetWebhookDashboardSummaryQueryHandler(repo, idEncryption, tenantless);

        var result = await handler.Handle(
            new GetWebhookDashboardSummaryQuery(Days: 30),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be("Webhook.Unauthorized");
        await repo
            .DidNotReceive()
            .GetAllByTenantAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetRecentWebhookDeliveriesQueryHandler),
        "Refuses cross-endpoint recent webhook deliveries for tenantless non-system callers"
    )]
    public async Task GetRecentDeliveries_WhenCallerIsTenantlessNonSystem_ShouldRefuseForbidden()
    {
        var repo = Substitute.For<IWebhookRepository>();
        var idEncryption = Substitute.For<IIdEncryptionService>();
        var tenantless = FakeCurrentUser.Authenticated().WithPermissions("webhooks.view");
        var handler = new GetRecentWebhookDeliveriesQueryHandler(repo, idEncryption, tenantless);

        var result = await handler.Handle(
            new GetRecentWebhookDeliveriesQuery(Status: "all", Limit: 20),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be("Webhook.Unauthorized");
        await repo
            .DidNotReceive()
            .GetRecentDeliveriesAsync(
                Arg.Any<Guid?>(),
                Arg.Any<string>(),
                Arg.Any<int>(),
                Arg.Any<Core.Domain.Enums.WebhookEnvironment?>(),
                Arg.Any<CancellationToken>()
            );
    }
}
