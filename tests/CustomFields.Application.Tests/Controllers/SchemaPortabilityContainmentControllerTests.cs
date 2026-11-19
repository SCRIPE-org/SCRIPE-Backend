using System.Reflection;
using API.Controllers;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using CustomFields.Application.Commands;
using CustomFields.Application.DTOs;
using CustomFields.Application.Queries;
using CustomFields.Application.SchemaPortability;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;

namespace CustomFields.Application.Tests.Controllers;

public sealed class SchemaPortabilityContainmentControllerTests
{
    private const string SafeMessage =
        "Schema portability is temporarily unavailable while its scope contract is upgraded.";

    private readonly ISender _mediator = Substitute.For<ISender>();
    private readonly CustomFieldsController _controller;

    public SchemaPortabilityContainmentControllerTests()
    {
        _controller = new CustomFieldsController(_mediator);
    }

    [Fact]
    public async Task ExportSchema_ShouldMapContainmentConflictToStable409Body()
    {
        _mediator
            .Send(Arg.Any<ExportSchemaQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure<SchemaBundle>(ContainmentError()));

        var action = await _controller.ExportSchema(null, CancellationToken.None);

        AssertStableConflict(action);
    }

    [Fact]
    public async Task ImportSchema_ShouldMapContainmentConflictToStable409Body()
    {
        _mediator
            .Send(Arg.Any<ImportSchemaBundleCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure<ImportSchemaBundleResult>(ContainmentError()));
        var bundle = new SchemaBundle(SchemaBundle.CurrentFormatVersion, null, [], []);

        var action = await _controller.ImportSchema(bundle, CancellationToken.None);

        AssertStableConflict(action);
    }

    [Theory]
    [InlineData(nameof(CustomFieldsController.ExportSchema))]
    [InlineData(nameof(CustomFieldsController.ImportSchema))]
    public void SchemaPortabilityActions_ShouldAdvertiseTheStable409Response(string methodName)
    {
        var method = typeof(CustomFieldsController).GetMethod(methodName);

        method.Should().NotBeNull();
        method!
            .GetCustomAttributes(typeof(ProducesResponseTypeAttribute), inherit: true)
            .Cast<ProducesResponseTypeAttribute>()
            .Should()
            .Contain(attribute =>
                attribute.StatusCode == StatusCodes.Status409Conflict
                && attribute.Type == typeof(ErrorResponse)
            );
    }

    [Fact]
    public void ExportSchema_ShouldRetainExactRouteAndPermissionContract()
    {
        var method = Action(nameof(CustomFieldsController.ExportSchema));

        method.GetCustomAttribute<HttpGetAttribute>()!.Template.Should().Be("schema");
        method
            .GetCustomAttributes<PermissionRequiredAttribute>(inherit: true)
            .Select(attribute => attribute.Permission)
            .Should()
            .Equal("custom-fields.export");
    }

    [Fact]
    public void ImportSchema_ShouldRetainExactRouteAndPermissionContract()
    {
        var method = Action(nameof(CustomFieldsController.ImportSchema));

        method.GetCustomAttribute<HttpPostAttribute>()!.Template.Should().Be("schema/import");
        method
            .GetCustomAttributes<PermissionRequiredAttribute>(inherit: true)
            .Select(attribute => attribute.Permission)
            .Should()
            .Equal("custom-field-groups.create", "custom-fields.create");
    }

    private static Error ContainmentError() =>
        Error.Conflict(SchemaPortabilityContainment.ErrorCode, SafeMessage);

    private static MethodInfo Action(string methodName) =>
        typeof(CustomFieldsController).GetMethod(methodName)!;

    private static void AssertStableConflict(IActionResult action)
    {
        var objectResult = action.Should().BeAssignableToAndWhich<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(StatusCodes.Status409Conflict);

        var body = objectResult.Value.Should().BeOfTypeAndWhich<ErrorResponse>().Subject;
        body.StatusCode.Should().Be(StatusCodes.Status409Conflict);
        body.ErrorCode.Should().Be(SchemaPortabilityContainment.ErrorCode);
        body.Message.Should().Be(SafeMessage);
        body.Errors.Should().BeNull();
    }
}
