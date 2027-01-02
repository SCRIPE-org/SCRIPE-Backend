using API.Controllers;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Integrations.Application.Queries;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using TestCommon.Authorization;

namespace AuthorizationGates.Tests;

/// <summary>
/// Refusal coverage for <see cref="ConnectDiscoveryController"/>, which omits
/// <c>[OperationalUserOnly]</c> so <c>X-API-Key</c> callers can invoke <c>whoami</c>
/// while refusing non-API-key callers inside the action.
/// </summary>
public sealed class ConnectDiscoveryAuthorizationRefusalTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    [Fact]
    public async Task WhoAmI_ShouldRefuse_WhenCallerIsNotAuthenticatedWithApiKey()
    {
        var mediator = Substitute.For<ISender>();
        var idEncryption = Substitute.For<IIdEncryptionService>();
        var caller = FakeCurrentUser.Authenticated().ForTenant(TenantA);
        var config = new ConfigurationBuilder().Build();

        var controller = new ConnectDiscoveryController(mediator, idEncryption, caller, config)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext(),
            },
        };

        var result = await controller.WhoAmI(CancellationToken.None);
        var objectResult = result.Should().BeOfType<ObjectResult>();
        objectResult.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
        var body = objectResult.Value.Should().BeOfType<ErrorResponse>();
        body.ErrorCode.Should().Be("ApiKey.Required");

        await mediator
            .DidNotReceive()
            .Send(Arg.Any<GetApiKeyByIdQuery>(), Arg.Any<CancellationToken>());
    }
}
