using API.Controllers;
using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Application.DTOs;
using Core.Application.Localization;
using CustomFields.Application.Commands;
using CustomFields.Application.DTOs;
using CustomFields.Application.Queries;
using CustomFields.Domain.Enums;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CustomFields.Application.Tests.Controllers;

/// <summary>
/// Regression coverage for CustomFieldsController's Result-&gt;HTTP status mapping.
///
/// Originally, every action hand-rolled its own mapping via ad-hoc `switch` expressions
/// (or a single fixed status). Those switches never had a case for ErrorType.Forbidden, so a
/// Forbidden result (e.g. produced by the shared FeatureCheckBehavior when a tenant's edition
/// doesn't include "CustomFields.Enabled") fell through to the default arm — 400 Bad Request
/// for Create/Update, 404 Not Found for Delete — instead of 403 Forbidden. That specific
/// Forbidden gap was fixed first (commit f4ea0712), still covered by the tests below.
///
/// The controller has since been migrated wholesale to the shared
/// <see cref="API.Extensions.ErrorResultExtensions.ErrorResult"/> helper (matching the
/// pattern used by ~30 other controllers, e.g. EditionCategoriesController), which closes
/// two remaining defects the Forbidden-only patch left behind:
/// - GetCustomField mapped EVERY failure to 404, regardless of the actual ErrorType
///   (harmless while the handler only ever returns NotFound, but a landmine for any future
///   Validation/Forbidden error from that handler).
/// - Create/Update's hand-rolled default arm mapped Validation errors to 400, inconsistent
///   with the sitewide convention (Core.Application.Common.ErrorResponse.FromError) of 422
///   for Validation.
/// </summary>
public sealed class CustomFieldsControllerStatusMappingTests
{
    private readonly ISender _mediator = Substitute.For<ISender>();
    private readonly CustomFieldsController _controller;

    public CustomFieldsControllerStatusMappingTests()
    {
        _controller = new CustomFieldsController(_mediator);
    }

    private static Error ForbiddenError() =>
        Error.Forbidden(
            "feature.notAvailable",
            "This feature is not available on your current plan."
        );

    private static Error ValidationError() =>
        Error.Validation("customFields.optionsRequired", "Options are required for Select fields.");

    [Fact]
    public async Task CreateCustomField_ShouldReturn403_WhenCommandResultIsForbidden()
    {
        _mediator
            .Send(Arg.Any<CreateCustomFieldCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure<string>(ForbiddenError()));

        var request = new CreateCustomFieldRequest(
            "contacts.person",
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

        var actionResult = await _controller.CreateCustomField(request, CancellationToken.None);

        var objectResult = actionResult.Should().BeAssignableToAndWhich<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
    }

    [Fact]
    public async Task UpdateCustomField_ShouldReturn403_WhenCommandResultIsForbidden()
    {
        _mediator
            .Send(Arg.Any<UpdateCustomFieldCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure(ForbiddenError()));

        var request = new UpdateCustomFieldRequest(
            "Shirt Size",
            null,
            null,
            null,
            false,
            null,
            0,
            true
        );

        var actionResult = await _controller.UpdateCustomField(
            "encrypted-id",
            request,
            CancellationToken.None
        );

        var objectResult = actionResult.Should().BeAssignableToAndWhich<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
    }

    [Fact]
    public async Task DeleteCustomField_ShouldReturn403_WhenCommandResultIsForbidden()
    {
        _mediator
            .Send(Arg.Any<DeleteCustomFieldCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure(ForbiddenError()));

        var actionResult = await _controller.DeleteCustomField(
            "encrypted-id",
            force: false,
            CancellationToken.None
        );

        var objectResult = actionResult.Should().BeAssignableToAndWhich<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
    }

    [Fact]
    public async Task GetCustomField_ShouldReturn404_WhenQueryResultIsNotFound()
    {
        _mediator
            .Send(Arg.Any<GetCustomFieldByIdQuery>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Failure<CustomFieldResponse>(
                    Error.NotFound(ErrorCodes.NotFound, "Custom field not found.")
                )
            );

        var actionResult = await _controller.GetCustomField("encrypted-id", CancellationToken.None);

        var objectResult = actionResult.Should().BeAssignableToAndWhich<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(StatusCodes.Status404NotFound);
    }

    [Fact]
    public async Task GetCustomField_ShouldReturn422_NotSwallowedAs404_WhenQueryResultIsValidation()
    {
        // Regression: GetCustomField used to do `result.IsSuccess ? Ok(...) : NotFound(...)`,
        // mapping EVERY error type to 404. A Validation-type failure must surface as 422, not 404.
        _mediator
            .Send(Arg.Any<GetCustomFieldByIdQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure<CustomFieldResponse>(ValidationError()));

        var actionResult = await _controller.GetCustomField("encrypted-id", CancellationToken.None);

        var objectResult = actionResult.Should().BeAssignableToAndWhich<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(StatusCodes.Status422UnprocessableEntity);
    }

    [Fact]
    public async Task GetCustomField_ShouldReturn403_NotSwallowedAs404_WhenQueryResultIsForbidden()
    {
        _mediator
            .Send(Arg.Any<GetCustomFieldByIdQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure<CustomFieldResponse>(ForbiddenError()));

        var actionResult = await _controller.GetCustomField("encrypted-id", CancellationToken.None);

        var objectResult = actionResult.Should().BeAssignableToAndWhich<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
    }

    [Fact]
    public async Task CreateCustomField_ShouldReturn422_NotBadRequest_WhenCommandResultIsValidation()
    {
        // Regression: the old hand-rolled switch's default arm mapped Validation (and anything
        // else unrecognized) to 400 Bad Request, inconsistent with ErrorResponse.FromError's
        // sitewide 422 convention for Validation.
        _mediator
            .Send(Arg.Any<CreateCustomFieldCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure<string>(ValidationError()));

        var request = new CreateCustomFieldRequest(
            "contacts.person",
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

        var actionResult = await _controller.CreateCustomField(request, CancellationToken.None);

        var objectResult = actionResult.Should().BeAssignableToAndWhich<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(StatusCodes.Status422UnprocessableEntity);
    }

    [Fact]
    public async Task UpdateCustomField_ShouldReturn422_NotBadRequest_WhenCommandResultIsValidation()
    {
        _mediator
            .Send(Arg.Any<UpdateCustomFieldCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure(ValidationError()));

        var request = new UpdateCustomFieldRequest(
            "Shirt Size",
            null,
            null,
            null,
            false,
            null,
            0,
            true
        );

        var actionResult = await _controller.UpdateCustomField(
            "encrypted-id",
            request,
            CancellationToken.None
        );

        var objectResult = actionResult.Should().BeAssignableToAndWhich<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(StatusCodes.Status422UnprocessableEntity);
    }

    [Fact]
    public async Task ExportCustomFieldDefinitions_ShouldSetFieldLevelSecuritySelfEnforcedKey()
    {
        _mediator
            .Send(Arg.Any<ExportCustomFieldDefinitionsQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure<ExportResult>(ForbiddenError()));

        var httpContext = new DefaultHttpContext();
        _controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

        await _controller.ExportCustomFieldDefinitions("crm.lead", ct: CancellationToken.None);

        httpContext.Items[FieldLevelSecurityKeys.SelfEnforced].Should().Be(true);
    }

    [Fact]
    public async Task ExportValues_ShouldSetFieldLevelSecuritySelfEnforcedKey()
    {
        _mediator
            .Send(Arg.Any<ExportCustomFieldValuesQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure<ExportResult>(ForbiddenError()));

        var httpContext = new DefaultHttpContext();
        var valuesController = new CustomFieldValuesController(_mediator)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
        };

        await valuesController.ExportValues("crm.lead", ct: CancellationToken.None);

        httpContext.Items[FieldLevelSecurityKeys.SelfEnforced].Should().Be(true);
    }
}
