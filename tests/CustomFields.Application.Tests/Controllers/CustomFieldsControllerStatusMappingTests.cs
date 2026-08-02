using API.Controllers;
using AstraFlow.Mediator;
using Core.Application.Common;
using CustomFields.Application.Commands;
using CustomFields.Application.DTOs;
using CustomFields.Domain.Enums;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CustomFields.Application.Tests.Controllers;

/// <summary>
/// Regression coverage for a real bug: CustomFieldsController maps command failures to
/// HTTP status codes via ad-hoc `switch` expressions per action. Those switches never had a
/// case for ErrorType.Forbidden, so a Forbidden result (e.g. produced by the shared
/// FeatureCheckBehavior when a tenant's edition doesn't include "CustomFields.Enabled")
/// fell through to the default arm — 400 Bad Request for Create/Update, 404 Not Found for
/// Delete — instead of 403 Forbidden.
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
        Error.Forbidden("feature.notAvailable", "This feature is not available on your current plan.");

    [Fact]
    public async Task CreateCustomField_ShouldReturn403_WhenCommandResultIsForbidden()
    {
        _mediator.Send(Arg.Any<CreateCustomFieldCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure<string>(ForbiddenError()));

        var request = new CreateCustomFieldRequest(
            "party.person", "shirt_size", "Shirt Size", null, CustomFieldValueType.Text, false, null, 0);

        var actionResult = await _controller.CreateCustomField(request, CancellationToken.None);

        var objectResult = actionResult.Should().BeAssignableTo<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
    }

    [Fact]
    public async Task UpdateCustomField_ShouldReturn403_WhenCommandResultIsForbidden()
    {
        _mediator.Send(Arg.Any<UpdateCustomFieldCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure(ForbiddenError()));

        var request = new UpdateCustomFieldRequest("Shirt Size", null, false, null, 0, true);

        var actionResult = await _controller.UpdateCustomField("encrypted-id", request, CancellationToken.None);

        var objectResult = actionResult.Should().BeAssignableTo<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
    }

    [Fact]
    public async Task DeleteCustomField_ShouldReturn403_WhenCommandResultIsForbidden()
    {
        _mediator.Send(Arg.Any<DeleteCustomFieldCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure(ForbiddenError()));

        var actionResult = await _controller.DeleteCustomField("encrypted-id", CancellationToken.None);

        var objectResult = actionResult.Should().BeAssignableTo<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
    }
}
