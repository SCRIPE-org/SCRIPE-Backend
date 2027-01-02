using System.Reflection;
using System.Text.Json;
using API.Controllers;
using API.Services;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Features.Webhooks.Commands;
using Core.Application.Localization;
using Core.Application.Services;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Infrastructure.Architecture;
using Integrations.Application.DTOs;
using Integrations.Application.Queries;
using Integrations.Domain.Entities;
using Integrations.Domain.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.Extensions.Configuration;
using NSubstitute;

namespace API.UnitTests.Controllers;

/// <summary>
/// Unit coverage for Wave D developer discovery (<c>whoami</c>, unlocked endpoints, FLS suppression)
/// and optional registered event types on webhook test deliveries.
/// </summary>
public sealed class ConnectDiscoveryAndWebhookTestEventTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid KeyId = Guid.Parse("11111111-1111-4111-8111-111111111111");

    private static IIdEncryptionService BuildIdEncryption()
    {
        var enc = Substitute.For<IIdEncryptionService>();
        enc.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc_{ci.Arg<Guid>():N}");
        enc.TryDecrypt(Arg.Any<string>()).Returns(KeyId);
        return enc;
    }

    private static IConfiguration BuildConfig(string? publicBaseUrl) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(
                publicBaseUrl is null
                    ? []
                    : new Dictionary<string, string?> { ["ApiKeys:PublicBaseUrl"] = publicBaseUrl }
            )
            .Build();

    [Fact]
    public async Task WhoAmI_ReturnsNonSecretIdentity_ForApiKeyCaller_AndRefusesHumanCaller()
    {
        var mediator = Substitute.For<ISender>();
        mediator
            .Send(Arg.Any<GetApiKeyByIdQuery>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new ApiKeyDetailResponse(
                        $"enc_{KeyId:N}",
                        "Booking Sync",
                        "",
                        "sc_live_ab",
                        "bookings.read, venues.read, withdrawn.scope, *",
                        null,
                        null,
                        true,
                        DateTime.UtcNow,
                        240,
                        null,
                        500000,
                        1,
                        80,
                        0,
                        0,
                        0,
                        null,
                        null,
                        null,
                        [],
                        Environment: ApiKeyEnvironment.Production
                    )
                )
            );

        var apiUser = Substitute.For<ICurrentUser>();
        apiUser.IsAuthenticated.Returns(true);
        apiUser.Id.Returns(KeyId);
        apiUser.TenantId.Returns(TenantA);

        var httpContext = new DefaultHttpContext();
        httpContext.Request.Scheme = "https";
        httpContext.Request.Host = new HostString("internal.example.invalid");
        httpContext.Items[ApiKeyRequestItemKeys.EffectiveSecurityContext] =
            new ApiKeyEffectiveSecurityContext(
                KeyId,
                TenantA,
                [],
                ["bookings.read", "venues.read"],
                new Dictionary<string, List<string>>(),
                new Dictionary<string, string>()
            );

        var controller = new ConnectDiscoveryController(
            mediator,
            BuildIdEncryption(),
            apiUser,
            BuildConfig("https://user:pass@api.example.invalid:8443/v1?x=1#frag")
        )
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
        };

        var ok = (await controller.WhoAmI()).Should().BeOfType<OkObjectResult>();
        var body = ok.Value.Should().BeOfType<ConnectWhoAmIResponse>();
        body.Authenticated.Should().BeTrue();
        body.KeyPrefix.Should().Be("sc_live_ab");
        body.ApiBaseUrl.Should().Be("https://api.example.invalid:8443");
        // Strictly reflects apiKeyContext.Permissions (excludes withdrawn/wildcard raw DB scopes).
        body.Scopes.Should().BeEquivalentTo(["bookings.read", "venues.read"]);
        body.Scopes.Should().NotContain("withdrawn.scope");
        body.Scopes.Should().NotContain("*");
        body.KeyId.Should().Be($"enc_{KeyId:N}");
        body.TenantId.Should().Be($"enc_{TenantA:N}");
        typeof(ConnectWhoAmIResponse).GetProperty("KeyHash").Should().BeNull();
        typeof(ConnectWhoAmIResponse).GetProperty("Secret").Should().BeNull();

        // Non-API-key human caller fails closed with 403.
        var humanContext = new DefaultHttpContext();
        var humanController = new ConnectDiscoveryController(
            mediator,
            BuildIdEncryption(),
            apiUser,
            BuildConfig(null)
        )
        {
            ControllerContext = new ControllerContext { HttpContext = humanContext },
        };
        var refused = (await humanController.WhoAmI()).Should().BeOfType<ObjectResult>();
        refused.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
    }

    [Fact]
    public async Task UnlockedEndpoints_ExcludesHumanOnly_MatchesGrantedScopes_AndEnforcesFls()
    {
        var descriptions = new ApiDescriptionGroupCollection(
            [
                new ApiDescriptionGroup(
                    "v1",
                    [
                        MakeApiDescription(
                            "GET",
                            "api/v{version:apiVersion}/bookings",
                            typeof(FakeMachineBookingsController),
                            nameof(FakeMachineBookingsController.ListBookings)
                        ),
                        MakeApiDescription(
                            "GET",
                            "api/v{version:apiVersion}/bookings/admin",
                            typeof(FakeHumanOnlyBookingsController),
                            nameof(FakeHumanOnlyBookingsController.ListAdminBookings)
                        ),
                        MakeApiDescription(
                            "GET",
                            "api/v{version:apiVersion}/bookings/platform",
                            typeof(FakePlatformPolicyBookingsController),
                            nameof(FakePlatformPolicyBookingsController.ListPlatformBookings)
                        ),
                        MakeApiDescription(
                            "GET",
                            "api/v{version:apiVersion}/bookings/internal",
                            typeof(FakeInternalBookingsController),
                            nameof(FakeInternalBookingsController.ListInternalBookings)
                        ),
                        MakeApiDescription(
                            "DELETE",
                            "api/v{version:apiVersion}/bookings/{id}",
                            typeof(FakeMachineBookingsController),
                            nameof(FakeMachineBookingsController.DeleteBooking)
                        ),
                    ]
                ),
            ],
            version: 1
        );
        var provider = Substitute.For<IApiDescriptionGroupCollectionProvider>();
        provider.ApiDescriptionGroups.Returns(descriptions);
        var discovery = new ApiKeyEndpointDiscoveryService(provider);

        var mediator = Substitute.For<ISender>();
        mediator
            .Send(Arg.Any<GetApiKeyByIdQuery>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new ApiKeyDetailResponse(
                        $"enc_{KeyId:N}",
                        "Sync",
                        "",
                        "sc_live_1",
                        "bookings.read",
                        null,
                        null,
                        true,
                        DateTime.UtcNow,
                        100,
                        null,
                        null,
                        1,
                        80,
                        0,
                        0,
                        0,
                        null,
                        null,
                        null,
                        []
                    )
                )
            );

        var caller = Substitute.For<ICurrentUser>();
        caller.TenantId.Returns(TenantA);
        caller.IsSystemProtectedUser.Returns(false);

        var controller = new ApiKeyInsightsController(mediator, caller)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    Request = { Scheme = "https", Host = new HostString("api.example.invalid") },
                },
            },
        };

        var ok = (
            await controller.GetUnlockedEndpoints(
                $"enc_{KeyId:N}",
                discovery,
                restrictedFieldsResolver: null,
                configuration: BuildConfig(null),
                ct: CancellationToken.None
            )
        )
            .Should()
            .BeOfType<OkObjectResult>();

        var payload = ok.Value.Should().BeOfType<ApiKeyUnlockedEndpointsResponse>();
        payload.IsScopesRestricted.Should().BeFalse();
        payload.WhoamiPath.Should().Be(ApiKeyPublicBaseUrlHelper.WhoamiPath);
        payload.TotalUnlockedCount.Should().Be(2);
        payload.Endpoints.Select(e => e.Path).Should().BeEquivalentTo([
            ApiKeyPublicBaseUrlHelper.WhoamiPath,
            "/api/v1/bookings",
        ]);
        payload.ErrorReference.Should().HaveCount(4);

        // FLS "scopes" restriction hides all scopes and endpoints cleanly.
        var resolver = Substitute.For<IRestrictedFieldsResolver>();
        resolver
            .GetRestrictedFieldsAsync("apikeys", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(["scopes"], StringComparer.OrdinalIgnoreCase));
        resolver
            .GetRestrictedFieldsAsync("integrations", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase));

        var restrictedOk = (
            await controller.GetUnlockedEndpoints(
                $"enc_{KeyId:N}",
                discovery,
                restrictedFieldsResolver: resolver,
                configuration: BuildConfig(null),
                ct: CancellationToken.None
            )
        )
            .Should()
            .BeOfType<OkObjectResult>();
        var restrictedBody = restrictedOk.Value.Should().BeOfType<ApiKeyUnlockedEndpointsResponse>();
        restrictedBody.IsScopesRestricted.Should().BeTrue();
        restrictedBody.TotalUnlockedCount.Should().Be(0);
        restrictedBody.Endpoints.Should().BeEmpty();
    }

    [Fact]
    public async Task TestWebhookSubscription_SupportsDefaultPing_RegisteredSampleEvent_AndRejectsUnknown()
    {
        var subId = Guid.NewGuid();
        var webhookService = Substitute.For<IWebhookService>();
        webhookService
            .TestAsync(subId, Arg.Any<CancellationToken>())
            .Returns(new WebhookTestResult(true, 200, 12.5, "ok", null));
        webhookService
            .TestAsync(subId, "invoice.paid", Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new WebhookTestResult(true, 202, 18.0, "accepted", null));

        var repo = Substitute.For<IWebhookRepository>();
        repo.GetByIdAsync(subId, Arg.Any<CancellationToken>())
            .Returns(
                new WebhookSubscription
                {
                    Id = subId,
                    TenantId = TenantA,
                    Url = "https://hooks.example.invalid/events",
                }
            );

        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("enc-sub").Returns(subId);

        var caller = Substitute.For<ICurrentUser>();
        caller.IsAuthenticated.Returns(true);
        caller.TenantId.Returns(TenantA);
        caller.ClaimTenantId.Returns(TenantA);
        caller.EffectiveTenantId.Returns(TenantA);

        var localizer = Substitute.For<ILocalizer>();
        var registry = new WebhookEventRegistry();
        registry.Register("invoice.paid", "Billing", "Invoice was paid");

        var handler = new TestWebhookSubscriptionCommandHandler(
            webhookService,
            repo,
            enc,
            caller,
            localizer,
            registry
        );

        // Default ping (no eventType)
        var ping = await handler.Handle(
            new TestWebhookSubscriptionCommand("enc-sub"),
            CancellationToken.None
        );
        ping.IsSuccess.Should().BeTrue();
        await webhookService.Received(1).TestAsync(subId, Arg.Any<CancellationToken>());

        // Registered sample event
        var sample = await handler.Handle(
            new TestWebhookSubscriptionCommand("enc-sub", " INVOICE.PAID "),
            CancellationToken.None
        );
        sample.IsSuccess.Should().BeTrue();
        sample.Value.StatusCode.Should().Be(202);
        await webhookService
            .Received(1)
            .TestAsync(
                subId,
                "invoice.paid",
                Arg.Is<string>(p => p.Contains("\"invoice.paid\"", StringComparison.Ordinal)),
                Arg.Any<CancellationToken>()
            );

        // Unknown event type fails validation (422)
        var invalid = await handler.Handle(
            new TestWebhookSubscriptionCommand("enc-sub", "bogus.unknown"),
            CancellationToken.None
        );
        invalid.IsSuccess.Should().BeFalse();
        invalid.Error.Code.Should().Be("Webhook.InvalidEventType");
        invalid.Error.Type.Should().Be(ErrorType.Validation);
    }

    private static ApiDescription MakeApiDescription(
        string httpMethod,
        string relativePath,
        Type controllerType,
        string methodName
    )
    {
        var methodInfo = controllerType.GetMethod(methodName)!;
        return new ApiDescription
        {
            HttpMethod = httpMethod,
            RelativePath = relativePath,
            ActionDescriptor = new ControllerActionDescriptor
            {
                ControllerTypeInfo = controllerType.GetTypeInfo(),
                MethodInfo = methodInfo,
                ActionName = methodName,
                EndpointMetadata =
                [
                    .. controllerType.GetCustomAttributes(inherit: true),
                    .. methodInfo.GetCustomAttributes(inherit: true),
                ],
            },
        };
    }

    [BelongsToModule("Bookings")]
    private sealed class FakeMachineBookingsController : ControllerBase
    {
        [PermissionRequired("bookings.read")]
        public IActionResult ListBookings() => Ok();

        [PermissionRequired("bookings.delete")]
        public IActionResult DeleteBooking() => NoContent();
    }

    [BelongsToModule("Bookings")]
    [OperationalUserOnly]
    private sealed class FakeHumanOnlyBookingsController : ControllerBase
    {
        [PermissionRequired("bookings.read")]
        public IActionResult ListAdminBookings() => Ok();
    }

    [BelongsToModule("Bookings")]
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "PlatformUserPolicy")]
    private sealed class FakePlatformPolicyBookingsController : ControllerBase
    {
        [PermissionRequired("bookings.read")]
        public IActionResult ListPlatformBookings() => Ok();
    }

    [BelongsToModule("Bookings")]
    [InternalServiceOnly]
    private sealed class FakeInternalBookingsController : ControllerBase
    {
        [PermissionRequired("bookings.read")]
        public IActionResult ListInternalBookings() => Ok();
    }
}
