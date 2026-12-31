using API.Controllers;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Localization;
using Integrations.Application.DTOs;
using Integrations.Application.Queries;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using TestCommon.Authorization;

namespace AuthorizationGates.Tests;

/// <summary>
/// Refusal coverage for <see cref="ApiKeyInsightsController.GetOwnerOptions"/>, which enforces
/// an in-code OR permission gate requiring <c>apikeys.create</c> or <c>apikeys.update</c> beyond
/// the action's <c>[PermissionRequired("apikeys.view")]</c> attribute.
/// </summary>
public sealed class ApiKeyInsightsAuthorizationRefusalTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    private readonly ISender _mediator = Substitute.For<ISender>();

    public ApiKeyInsightsAuthorizationRefusalTests()
    {
        _mediator
            .Send(Arg.Any<GetApiKeyOwnerOptionsQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<ApiKeyOwnerOptionDto>>([]));
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(ApiKeyInsightsController),
        "apikeys.create or apikeys.update gates GetOwnerOptions for read-only callers"
    )]
    public async Task GetOwnerOptions_ShouldRefuse_WhenCallerLacksCreateAndUpdatePermissions()
    {
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions("apikeys.view");

        var result = await BuildController(caller)
            .GetOwnerOptions(search: null, take: 50, ct: CancellationToken.None);

        var objectResult = result.Should().BeOfType<ObjectResult>();
        objectResult.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
        var body = objectResult.Value.Should().BeOfType<ErrorResponse>();
        body.ErrorCode.Should().Be("ApiKey.OwnerOptionsForbidden");

        await _mediator
            .DidNotReceive()
            .Send(Arg.Any<GetApiKeyOwnerOptionsQuery>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(ApiKeyInsightsController),
        "Refuses GetOwnerOptions when caller has no tenant context"
    )]
    public async Task GetOwnerOptions_ShouldRefuse_WhenCallerHasNoTenantContext()
    {
        var caller = FakeCurrentUser
            .Authenticated()
            .WithPermissions("apikeys.view", "apikeys.create");

        var result = await BuildController(caller)
            .GetOwnerOptions(search: null, take: 50, ct: CancellationToken.None);

        var objectResult = result.Should().BeOfType<ObjectResult>();
        objectResult.StatusCode.Should().Be(StatusCodes.Status401Unauthorized);
        var body = objectResult.Value.Should().BeOfType<ErrorResponse>();
        body.ErrorCode.Should().Be(ErrorCodes.NotAuthenticated);

        await _mediator
            .DidNotReceive()
            .Send(Arg.Any<GetApiKeyOwnerOptionsQuery>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetOwnerOptions_ShouldAllow_WhenCallerHasCreatePermission()
    {
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions("apikeys.view", "apikeys.create");

        var result = await BuildController(caller)
            .GetOwnerOptions(search: null, take: 50, ct: CancellationToken.None);

        result.Should().BeOfType<OkObjectResult>();
        await _mediator
            .Received(1)
            .Send(Arg.Any<GetApiKeyOwnerOptionsQuery>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetOwnerOptions_ShouldAllow_WhenCallerHasUpdatePermission()
    {
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions("apikeys.view", "apikeys.update");

        var result = await BuildController(caller)
            .GetOwnerOptions(search: null, take: 50, ct: CancellationToken.None);

        result.Should().BeOfType<OkObjectResult>();
        await _mediator
            .Received(1)
            .Send(Arg.Any<GetApiKeyOwnerOptionsQuery>(), Arg.Any<CancellationToken>());
    }

    private ApiKeyInsightsController BuildController(FakeCurrentUser caller) =>
        new(_mediator, caller)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };
}
