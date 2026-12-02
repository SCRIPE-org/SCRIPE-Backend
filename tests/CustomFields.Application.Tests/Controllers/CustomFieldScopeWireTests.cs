using System.Text.Json;
using API.Controllers;
using AstraFlow.Mediator;
using Core.Application.Common;
using CustomFields.Application.Commands;
using CustomFields.Application.DTOs;
using CustomFields.Domain.Enums;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CustomFields.Application.Tests.Controllers;

public sealed class CustomFieldScopeWireTests
{
    private readonly ISender _mediator = Substitute.For<ISender>();
    private readonly CustomFieldsController _controller;

    public CustomFieldScopeWireTests()
    {
        _controller = new CustomFieldsController(_mediator);
        _mediator
            .Send(Arg.Any<CreateCustomFieldCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result<string>.Success("enc-new-id"));
        _mediator
            .Send(Arg.Any<UpdateCustomFieldCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
    }

    [Theory]
    [InlineData(CustomFieldScope.Tenant, "tenant")]
    [InlineData(CustomFieldScope.PlatformOnly, "platform")]
    [InlineData(CustomFieldScope.Global, "global")]
    public void Scope_ShouldUseExactLowercaseWireTokens(
        CustomFieldScope scope,
        string expectedToken
    )
    {
        var json = JsonSerializer.Serialize(
            scope,
            new JsonSerializerOptions(JsonSerializerDefaults.Web)
        );

        json.Should().Be($"\"{expectedToken}\"");
    }

    [Theory]
    [InlineData("tenant", CustomFieldScope.Tenant)]
    [InlineData("platform", CustomFieldScope.PlatformOnly)]
    [InlineData("global", CustomFieldScope.Global)]
    public void CreateRequest_ShouldAcceptExactLowercaseScopeTokens(
        string token,
        CustomFieldScope expectedScope
    )
    {
        var request = JsonSerializer.Deserialize<CreateCustomFieldRequest>(
            CreateJson(token),
            new JsonSerializerOptions(JsonSerializerDefaults.Web)
        );

        request.Should().NotBeNull();
        request!.Scope.Should().Be(expectedScope);
    }

    [Theory]
    [InlineData("Tenant")]
    [InlineData("PLATFORM")]
    [InlineData("Global")]
    [InlineData("platform-only")]
    public void CreateRequest_ShouldRejectNonCanonicalScopeTokens(string token)
    {
        var act = () =>
            JsonSerializer.Deserialize<CreateCustomFieldRequest>(
                CreateJson(token),
                new JsonSerializerOptions(JsonSerializerDefaults.Web)
            );

        act.Should().Throw<JsonException>();
    }

    [Fact]
    public async Task CreateController_ShouldForwardScopeAndLegacyPresenceExactly()
    {
        var request = CreateRequest() with
        {
            Scope = CustomFieldScope.PlatformOnly,
            IsGlobal = false,
        };

        await _controller.CreateCustomField(request, CancellationToken.None);

        await _mediator
            .Received(1)
            .Send(
                Arg.Is<CreateCustomFieldCommand>(command =>
                    command.Scope == CustomFieldScope.PlatformOnly && command.IsGlobal == false
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task UpdateController_ShouldForwardScopeOnlyForImmutableValidation()
    {
        var request = new UpdateCustomFieldRequest(
            "Label",
            null,
            null,
            null,
            false,
            null,
            0,
            true,
            Scope: CustomFieldScope.Global,
            IsGlobal: true
        );

        await _controller.UpdateCustomField("enc-id", request, CancellationToken.None);

        await _mediator
            .Received(1)
            .Send(
                Arg.Is<UpdateCustomFieldCommand>(command =>
                    command.Scope == CustomFieldScope.Global && command.IsGlobal == true
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Theory]
    [InlineData(CustomFieldScopeErrorCodes.Required)]
    [InlineData(CustomFieldScopeErrorCodes.Conflict)]
    [InlineData(CustomFieldScopeErrorCodes.Immutable)]
    public async Task CreateController_ShouldReturn422_ForStableScopeValidationCodes(string code)
    {
        _mediator
            .Send(Arg.Any<CreateCustomFieldCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure<string>(Error.Validation(code, "Scope validation failed.")));

        var actionResult = await _controller.CreateCustomField(
            CreateRequest(),
            CancellationToken.None
        );

        actionResult
            .Should()
            .BeAssignableToAndWhich<ObjectResult>()
            .Which.StatusCode.Should()
            .Be(StatusCodes.Status422UnprocessableEntity);
    }

    [Fact]
    public async Task CreateController_ShouldReturn403_ForNonOracularScopeForbidden()
    {
        _mediator
            .Send(Arg.Any<CreateCustomFieldCommand>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Failure<string>(
                    Error.Forbidden(CustomFieldScopeErrorCodes.Forbidden, "Scope is unavailable.")
                )
            );

        var actionResult = await _controller.CreateCustomField(
            CreateRequest(),
            CancellationToken.None
        );

        actionResult
            .Should()
            .BeAssignableToAndWhich<ObjectResult>()
            .Which.StatusCode.Should()
            .Be(StatusCodes.Status403Forbidden);
    }

    private static CreateCustomFieldRequest CreateRequest() =>
        new(
            "party.person",
            "shirt_size",
            "Shirt Size",
            null,
            null,
            null,
            CustomFieldValueType.Text,
            false,
            null,
            0
        );

    private static string CreateJson(string scope) =>
        $$"""
            {
              "entityTypeKey": "party.person",
              "key": "shirt_size",
              "labelEn": "Shirt size",
              "valueType": 0,
              "isRequired": false,
              "sortOrder": 0,
              "scope": "{{scope}}"
            }
            """;
}
