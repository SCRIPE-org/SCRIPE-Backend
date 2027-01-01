using API.Controllers;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Integrations.Application.Commands;
using Integrations.Application.Queries;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Integrations.Application.Tests.Controllers;

/// <summary>
/// Regression coverage for IntegrationsController's ApiKey tenant guard.
///
/// Every ApiKey action used to resolve its tenant as `_currentUser.TenantId ?? Guid.Empty`,
/// silently substituting a fake "empty" tenant for a caller with no tenant context (e.g. an
/// unimpersonated platform Super User). ApiKey.TenantId is non-nullable and this module has no
/// global/system-row design for API keys, so that fake tenant meant Create would persist a
/// data-integrity-junk row, and every other action would silently return not-found/empty against
/// a nonexistent tenant with no signal to the caller about why. The shared TryGetTenantId helper
/// now rejects cleanly with 401 instead, before the mediator (and hence any handler) ever sees a
/// fabricated tenant id. Only Create+Get are covered directly (per the fix's own guidance) since
/// all ApiKey actions route through the same shared helper.
/// </summary>
public sealed class IntegrationsControllerTenantGuardTests
{
    private readonly ISender _mediator = Substitute.For<ISender>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IntegrationsController _controller;

    public IntegrationsControllerTenantGuardTests()
    {
        _controller = new IntegrationsController(_mediator, _currentUser);
    }

    [Fact]
    public async Task CreateApiKey_NoTenantContext_ReturnsUnauthorized_AndNeverReachesMediator()
    {
        _currentUser.TenantId.Returns((Guid?)null);
        var request = new CreateApiKeyRequest("Test Key", "apikeys.view", 30);

        var actionResult = await _controller.CreateApiKey(request, CancellationToken.None);

        var objectResult = actionResult.Should().BeAssignableToAndWhich<ObjectResult>().Which;
        objectResult.StatusCode.Should().Be(StatusCodes.Status401Unauthorized);

        // The real bug: previously this would silently proceed with Guid.Empty as the "tenant"
        // and persist a data-integrity-junk ApiKey row. Now the mediator must never be invoked.
        await _mediator
            .DidNotReceive()
            .Send(Arg.Any<CreateApiKeyCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetApiKeys_NoTenantContext_ReturnsUnauthorized_AndNeverReachesMediator()
    {
        _currentUser.TenantId.Returns((Guid?)null);

        var actionResult = await _controller.GetApiKeys(1, 20, CancellationToken.None);

        var objectResult = actionResult.Should().BeAssignableToAndWhich<ObjectResult>().Which;
        objectResult.StatusCode.Should().Be(StatusCodes.Status401Unauthorized);

        // Previously this would silently query against Guid.Empty and return an empty page,
        // with no signal to the caller about why -- instead of a query that never runs at all.
        await _mediator
            .DidNotReceive()
            .Send(Arg.Any<GetApiKeysQuery>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UnavailableTenantQuotaReturnsServiceUnavailableWithoutKeyMaterial()
    {
        _currentUser.TenantId.Returns(Guid.NewGuid());
        _mediator
            .Send(Arg.Any<CreateApiKeyCommand>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Failure<CreateApiKeyResult>(
                    Error.ServiceUnavailable("ApiKey.QuotaUnavailable", "Quota unavailable.")
                )
            );

        var request = new CreateApiKeyRequest("Test", "apikeys.view", 30);
        var result = await _controller.CreateApiKey(request);

        var response = result.Should().BeAssignableToAndWhich<ObjectResult>().Which;
        response.StatusCode.Should().Be(StatusCodes.Status503ServiceUnavailable);
        var body = response.Value.Should().BeAssignableToAndWhich<ErrorResponse>().Which;
        body.ErrorCode.Should().Be("ApiKey.QuotaUnavailable");
    }

    [Fact]
    public async Task CreateApiKey_WithTenantContext_PassesResolvedTenantId_ToTheMediator()
    {
        // Sanity check that the guard only rejects the no-tenant case -- a real tenant still
        // flows through to the command exactly as before.
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _mediator
            .Send(Arg.Any<CreateApiKeyCommand>(), Arg.Any<CancellationToken>())
            .Returns(
                Result<CreateApiKeyResult>.Success(new CreateApiKeyResult("sc_live_x", "enc-id"))
            );

        var request = new CreateApiKeyRequest("Test Key", "apikeys.view", 30);

        var actionResult = await _controller.CreateApiKey(request, CancellationToken.None);

        actionResult
            .Should()
            .BeAssignableToAndWhich<ObjectResult>()
            .Which.StatusCode.Should()
            .Be(StatusCodes.Status201Created);
        await _mediator
            .Received(1)
            .Send(
                Arg.Is<CreateApiKeyCommand>(c => c.TenantId == tenantId),
                Arg.Any<CancellationToken>()
            );
    }
}
