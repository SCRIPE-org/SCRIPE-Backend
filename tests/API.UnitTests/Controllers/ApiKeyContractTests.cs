using System.Reflection;
using System.Text.Json;
using API.Controllers;
using Asp.Versioning;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Idempotency;
using Integrations.Application.Commands;
using Integrations.Application.DTOs;
using Integrations.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using NSubstitute;

namespace API.UnitTests.Controllers;

public sealed class ApiKeyContractTests
{
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly ICurrentUser _user = Substitute.For<ICurrentUser>();
    private readonly ISender _sender = Substitute.For<ISender>();
    private readonly IntegrationsController _controller;

    public ApiKeyContractTests()
    {
        _user.TenantId.Returns(_tenant);
        _controller = new IntegrationsController(_sender, _user);
    }

    [Theory]
    [InlineData("GET", "apikeys", "view", 200)]
    [InlineData("GET", "apikeys/{id}", "view", 200)]
    [InlineData("GET", "apikeys/{id}/stats", "view", 200)]
    [InlineData("GET", "apikeys/{id}/activity", "view", 200)]
    [InlineData("GET", "apikeys/{id}/chart-data", "view", 200)]
    [InlineData("POST", "apikeys", "create", 201)]
    [InlineData("PUT", "apikeys/{id}", "update", 204)]
    [InlineData("POST", "apikeys/{id}/rotate", "update", 200)]
    [InlineData("DELETE", "apikeys/{id}", "delete", 204)]
    [InlineData("DELETE", "apikeys/{id}/permanent", "delete", 204)]
    public void V1DeclaresConsoleRoutesPermissionsAndSuccessStatus(
        string verb,
        string path,
        string permission,
        int status
    )
    {
        var controller = typeof(IntegrationsController);
        controller
            .GetCustomAttribute<RouteAttribute>()!
            .Template.Should()
            .Be("api/v{version:apiVersion}/[controller]");
        Assert.Contains(
            new ApiVersion(1, 0),
            controller.GetCustomAttribute<ApiVersionAttribute>()!.Versions
        );
        Assert.NotNull(controller.GetCustomAttribute<OperationalUserOnlyAttribute>());
        Assert.Null(controller.GetCustomAttribute<AllowAnonymousAttribute>());

        var action = Assert.Single(controller.GetMethods(), method =>
            method
                .GetCustomAttributes<HttpMethodAttribute>()
                .Any(route => route.Template == path && route.HttpMethods.Contains(verb))
        );
        Assert.Null(action.GetCustomAttribute<AllowAnonymousAttribute>());
        action
            .GetCustomAttribute<PermissionRequiredAttribute>()!
            .Permission.Should()
            .Be($"apikeys.{permission}");
        Assert.Contains(action.GetCustomAttributes<ProducesResponseTypeAttribute>(), x =>
            x.StatusCode == status
        );
    }

    [Fact]
    public async Task MissingTenantStopsReadsAndIssuanceBeforeDispatch()
    {
        _user.TenantId.Returns((Guid?)null);
        var request = new CreateApiKeyRequest("fixture", "events.read", null);
        foreach (
            var action in new[]
            {
                await _controller.GetApiKeys(),
                await _controller.CreateApiKey(request),
                await _controller.RotateApiKey("opaque"),
            }
        )
        {
            var response = Assert.IsType<ObjectResult>(action);
            Assert.Equal(401, response.StatusCode);
            Assert.Equal(401, Assert.IsType<ErrorResponse>(response.Value).StatusCode);
        }
        Assert.Empty(_sender.ReceivedCalls());
    }

    [Fact]
    public async Task CreateAndRotateReturnTheConsoleReceipt()
    {
        var legacy = JsonSerializer.Deserialize<CreateApiKeyRequest>(
            """{"name":"fixture","scopes":"events.read"}""",
            JsonSerializerOptions.Web
        )!;
        var issued = new CreateApiKeyResult("synthetic-initial", "opaque");
        var rotated = new CreateApiKeyResult("synthetic-replacement", "opaque");
        _sender
            .Send(Arg.Any<CreateApiKeyCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(issued));
        _sender
            .Send(Arg.Any<RotateApiKeyCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(rotated));

        var create = Assert.IsType<CreatedResult>(await _controller.CreateApiKey(legacy));
        var rotate = Assert.IsType<OkObjectResult>(await _controller.RotateApiKey("opaque"));
        AssertReceipt(create, issued);
        AssertReceipt(rotate, rotated);
        var commands = _sender.ReceivedCalls().Select(call => call.GetArguments()[0]).ToArray();
        Assert.Equal(2, commands.Length);
        Assert.Equal(new CreateApiKeyCommand(_tenant, "fixture", "events.read", null), commands[0]);
        Assert.Equal(new RotateApiKeyCommand("opaque", _tenant), commands[1]);
        Assert.All(commands, command =>
            Assert.IsAssignableFrom<IContainsSecretsInResponse>(command)
        );
        Assert.All(commands, command => Assert.IsAssignableFrom<IIdempotentCommand>(command));
    }

    private static void AssertReceipt(ObjectResult response, CreateApiKeyResult expected)
    {
        var json = JsonSerializer.SerializeToElement(response.Value, JsonSerializerOptions.Web);
        Assert.Equal(expected.Id, json.GetProperty("id").GetString());
        Assert.Equal(expected.PlainTextKey, json.GetProperty("plainTextKey").GetString());
    }

    [Fact]
    public async Task ConsoleSettingsReachTheCorrectCreateAndUpdateFields()
    {
        var create = JsonSerializer.Deserialize<CreateApiKeyRequest>(
            """
            {
                "name":"fixture", "scopes":"events.read", "expiryDays":90, "description":"sync",
                "rateLimitPerMinute":60, "monthlyQuota":1000, "ipWhitelist":"192.0.2.5"
            }
            """,
            JsonSerializerOptions.Web
        )!;
        var update = JsonSerializer.Deserialize<UpdateApiKeyRequest>(
            """
            {
                "description":"edited", "rateLimitPerMinute":45, "monthlyQuota":900,
                "quotaResetDay":12, "alertThresholdPercent":75, "ipWhitelist":"192.0.2.6"
            }
            """,
            JsonSerializerOptions.Web
        )!;
        _sender
            .Send(Arg.Any<CreateApiKeyCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new CreateApiKeyResult("synthetic", "opaque")));
        _sender
            .Send(Arg.Any<UpdateApiKeyCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        await _controller.CreateApiKey(create);
        await _controller.UpdateApiKey("opaque", update);

        var commands = _sender.ReceivedCalls().Select(call => call.GetArguments()[0]).ToArray();
        Assert.Equal(
            new CreateApiKeyCommand(
                _tenant,
                "fixture",
                "events.read",
                90,
                "sync",
                60,
                1000,
                "192.0.2.5"
            ),
            commands[0]
        );
        var edit = Assert.IsType<UpdateApiKeyCommand>(commands[1]);
        Assert.Equal("edited", edit.Description);
        Assert.Equal(45, edit.RateLimitPerMinute);
        Assert.Equal(900, edit.MonthlyQuota);
        Assert.Equal(12, edit.QuotaResetDay);
        Assert.Equal(75, edit.AlertThresholdPercent);
        Assert.Equal("192.0.2.6", edit.IpWhitelist);
        Assert.Null(edit.Scopes);
    }

    [Theory]
    [InlineData(422, "ApiKey.QuotaExceeded")]
    [InlineData(503, "ApiKey.QuotaUnavailable")]
    public async Task CapacityDenialsPreserveTheMachineReadableReason(int status, string code)
    {
        var error =
            status == 422
                ? Error.Validation(code, "limit")
                : Error.ServiceUnavailable(code, "unknown");
        _sender
            .Send(Arg.Any<CreateApiKeyCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure<CreateApiKeyResult>(error));

        var action = await _controller.CreateApiKey(
            new CreateApiKeyRequest("fixture", "events.read", 7)
        );
        var response = Assert.IsType<ObjectResult>(action);
        var body = Assert.IsType<ErrorResponse>(response.Value);
        Assert.Equal(status, response.StatusCode);
        var json = JsonSerializer.SerializeToElement(body, JsonSerializerOptions.Web);
        Assert.Equal(status, json.GetProperty("statusCode").GetInt32());
        Assert.Equal(code, json.GetProperty("errorCode").GetString());
    }

    [Theory]
    [InlineData("{}", null, null)]
    [InlineData("""{"scopes":null,"monthlyQuota":null}""", null, null)]
    [InlineData("""{"scopes":"","monthlyQuota":0}""", "", 0)]
    [InlineData("""{"scopes":"events.read","monthlyQuota":200}""", "events.read", 200)]
    public async Task PutPreservesOmissionClearAndZero(string json, string? scopes, int? quota)
    {
        var userId = Guid.NewGuid();
        _user.Id.Returns(userId);
        _user.Username.Returns("operator");
        var request = JsonSerializer.Deserialize<UpdateApiKeyRequest>(
            json,
            JsonSerializerOptions.Web
        )!;
        _sender
            .Send(Arg.Any<UpdateApiKeyCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        Assert.IsType<NoContentResult>(await _controller.UpdateApiKey("opaque", request));
        var sent = Assert.Single(_sender.ReceivedCalls());
        var command = Assert.IsType<UpdateApiKeyCommand>(sent.GetArguments()[0]);
        Assert.Equal(_tenant, command.TenantId);
        Assert.Equal("opaque", command.KeyId);
        Assert.Equal(userId.ToString(), command.ChangedByUserId);
        Assert.Equal("operator", command.ChangedByUserName);
        Assert.Equal(scopes, command.Scopes);
        Assert.Equal(quota, command.MonthlyQuota);
        Assert.Null(command.QuotaResetDay);
        Assert.Null(command.AlertThresholdPercent);
    }

    [Fact]
    public async Task ListAndActivityKeepIndependentDefaultsAndPageLimits()
    {
        _sender
            .Send(Arg.Any<GetApiKeysQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(PagedResult<ApiKeyResponse>.Empty()));
        _sender
            .Send(Arg.Any<GetApiKeyActivityQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(PagedResult<ApiKeyActivityEntry>.Empty()));

        await _controller.GetApiKeys();
        await _controller.GetApiKeys(page: 2, pageSize: 101);
        await _controller.GetApiKeyActivity("opaque");
        await _controller.GetApiKeyActivity(
            "opaque",
            page: 3,
            pageSize: 500,
            method: "GET",
            statusCode: 429,
            sortBy: "statusCode",
            sortDesc: false
        );

        var queries = _sender.ReceivedCalls().Select(call => call.GetArguments()[0]).ToArray();
        Assert.Equal(4, queries.Length);
        Assert.Equal(new GetApiKeysQuery(_tenant, 1, 20), queries[0]);
        Assert.Equal(new GetApiKeysQuery(_tenant, 2, 100), queries[1]);
        Assert.Equal(new GetApiKeyActivityQuery("opaque", _tenant, 1, 50), queries[2]);
        Assert.Equal(
            new GetApiKeyActivityQuery(
                "opaque",
                _tenant,
                3,
                100,
                MethodFilter: "GET",
                StatusCodeFilter: 429,
                SortBy: "statusCode",
                SortDesc: false
            ),
            queries[3]
        );
    }

    [Fact]
    public async Task ChartKeepsExplicitUtcBoundsAndFilters()
    {
        var end = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
        var start = end.AddDays(-30);
        _sender
            .Send(Arg.Any<GetApiKeyChartDataQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<ApiKeyChartDataPoint>>([]));

        await _controller.GetApiKeyChartData("opaque", "daily", start, end, "fixture", "2xx");

        var sent = Assert.Single(_sender.ReceivedCalls());
        Assert.Equal(
            new GetApiKeyChartDataQuery(
                "opaque",
                _tenant,
                ChartGranularity.Daily,
                start,
                end,
                "fixture",
                "2xx"
            ),
            sent.GetArguments()[0]
        );
    }

    [Theory]
    [InlineData("hourly", ChartGranularity.Hourly)]
    [InlineData("daily", ChartGranularity.Daily)]
    [InlineData("unknown", ChartGranularity.Hourly)]
    public async Task ChartPreservesTheUtcWindowAndBucketFallback(
        string value,
        ChartGranularity expected
    )
    {
        _sender
            .Send(Arg.Any<GetApiKeyChartDataQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<ApiKeyChartDataPoint>>([]));
        var before = DateTime.UtcNow;
        await _controller.GetApiKeyChartData("opaque", granularity: value, statusCodeGroup: "4xx");
        var sent = Assert.Single(_sender.ReceivedCalls());
        var query = Assert.IsType<GetApiKeyChartDataQuery>(sent.GetArguments()[0]);
        Assert.Equal(expected, query.Granularity);
        Assert.Equal("4xx", query.StatusCodeGroup);
        Assert.Equal(DateTimeKind.Utc, query.EndDate.Kind);
        Assert.InRange(query.EndDate, before, DateTime.UtcNow);
        Assert.Equal(TimeSpan.FromHours(24), query.EndDate - query.StartDate);
    }

    [Fact]
    public async Task PutPreservesExpirationPolicyAndClearFlag()
    {
        var userId = Guid.NewGuid();
        _user.Id.Returns(userId);
        _user.Username.Returns("operator");
        _sender
            .Send(Arg.Any<UpdateApiKeyCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        var futureIso = "2028-06-15T12:00:00Z";
        var setRequest = JsonSerializer.Deserialize<UpdateApiKeyRequest>(
            $$$"""{"expiresAt":"{{{futureIso}}}"}""",
            JsonSerializerOptions.Web
        )!;
        var clearRequest = JsonSerializer.Deserialize<UpdateApiKeyRequest>(
            """{"clearExpiration":true}""",
            JsonSerializerOptions.Web
        )!;

        Assert.IsType<NoContentResult>(await _controller.UpdateApiKey("opaque", setRequest));
        Assert.IsType<NoContentResult>(await _controller.UpdateApiKey("opaque", clearRequest));

        var commands = _sender
            .ReceivedCalls()
            .Select(call => Assert.IsType<UpdateApiKeyCommand>(call.GetArguments()[0]))
            .ToArray();
        Assert.Equal(
            new DateTime(2028, 6, 15, 12, 0, 0, DateTimeKind.Utc),
            commands[0].ExpiresAt?.ToUniversalTime()
        );
        Assert.False(commands[0].ClearExpiration);
        Assert.Null(commands[1].ExpiresAt);
        Assert.True(commands[1].ClearExpiration);
    }
}
