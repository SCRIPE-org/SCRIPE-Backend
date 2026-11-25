using API.Controllers;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Features.MessageTemplates.Commands;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;

namespace API.UnitTests.Controllers;

/// <summary>
/// Verifies that <see cref="MessageTemplatesController.Update"/> binds <see cref="UpdateMessageTemplateRequest"/>
/// without requiring <c>id</c> in the JSON request body and forwards the route <c>id</c> into
/// <see cref="UpdateMessageTemplateCommand"/>.
/// </summary>
public sealed class MessageTemplatesControllerUpdateTests
{
    [Fact]
    public async Task Update_ShouldMapRouteIdAndBodyPayloadIntoUpdateMessageTemplateCommand()
    {
        var mediator = Substitute.For<ISender>();
        var renderer = Substitute.For<ITemplateRenderer>();
        UpdateMessageTemplateCommand? capturedCommand = null;

        mediator
            .Send(
                Arg.Any<UpdateMessageTemplateCommand>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(callInfo =>
            {
                capturedCommand = callInfo.Arg<UpdateMessageTemplateCommand>();
                return Result.Success();
            });

        var controller = new MessageTemplatesController(mediator, renderer);

        var rowVersion = new byte[] { 1, 2, 3, 4 };
        var request = new UpdateMessageTemplateRequest(
            Subject: "[SCRIPE UAT] Edited Subject",
            Body: "<div><p>Hello {{ user_name }}</p></div>",
            IsActive: true,
            Description: "Updated template description",
            PlaceholderSchema: "{\"properties\":{\"user_name\":{\"type\":\"string\"}}}",
            DesignVariables: "{\"accentColor\":\"#4F46E5\"}",
            Category: "Transactional",
            Tags: "uat,onboarding"
        )
        {
            RowVersion = rowVersion,
        };

        var actionResult = await controller.Update("enc_tpl_123", request);

        actionResult.Should().BeOfType<NoContentResult>();
        capturedCommand.Should().NotBeNull();
        capturedCommand!.Id.Should().Be("enc_tpl_123");
        capturedCommand.Subject.Should().Be("[SCRIPE UAT] Edited Subject");
        capturedCommand.Body.Should().Be("<div><p>Hello {{ user_name }}</p></div>");
        capturedCommand.IsActive.Should().BeTrue();
        capturedCommand.Description.Should().Be("Updated template description");
        capturedCommand.PlaceholderSchema.Should().Contain("user_name");
        capturedCommand.DesignVariables.Should().Contain("#4F46E5");
        capturedCommand.Category.Should().Be("Transactional");
        capturedCommand.Tags.Should().Be("uat,onboarding");
        capturedCommand.RowVersion.Should().Equal(rowVersion);
    }

    [Fact]
    public void UpdateRequest_ShouldNotRequireIdPropertyInBody()
    {
        typeof(UpdateMessageTemplateRequest).GetProperty("Id").Should().BeNull();
    }
}
