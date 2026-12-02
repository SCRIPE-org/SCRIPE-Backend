using AstraFlow.Assertions;
using Core.Application.Features.MessageTemplates.Commands;
using Xunit;

namespace Core.Application.Tests.Features.MessageTemplates;

/// <summary>
/// Regression tests verifying that <see cref="CreateMessageTemplateCommandValidator"/> and
/// <see cref="UpdateMessageTemplateCommandValidator"/> honor <c>MessageTemplate</c> entity
/// length boundaries (50,000-char HTML bodies, 2,000-char design JSON, 4,000-char schemas).
/// </summary>
public sealed class MessageTemplateCommandValidatorTests
{
    private const string PlatformDefaultDesignVariables =
        @"{""primaryColor"":""#C6FF00"",""primaryForeground"":""#0D0D0E"",""secondaryColor"":""#3F4347"",""backgroundColor"":""#050506"",""textColor"":""#F7F8F5"",""fontFamily"":""'Segoe UI', Roboto, 'Helvetica Neue', Arial, sans-serif"",""headerFontSize"":""25"",""bodyFontSize"":""15"",""borderRadius"":""16"",""logoUrl"":"""",""footerText"":""© {{CurrentYear}} SCRIPE. All rights reserved.""}";

    private static readonly string RealisticHtmlBody =
        "<html><body style=\"background-color:#050506;color:#F7F8F5;\">"
        + new string('A', 1200)
        + "<p>Hello {{Name}}, welcome to {{CompanyName}}!</p></body></html>";

    [Fact]
    public void CreateValidator_AcceptsRealisticHtmlBodyAndDefaultDesignVariablesOver200Chars()
    {
        PlatformDefaultDesignVariables.Length.Should().BeGreaterThan(200);
        RealisticHtmlBody.Length.Should().BeGreaterThan(200);

        var validator = new CreateMessageTemplateCommandValidator();
        var command = new CreateMessageTemplateCommand(
            Key: "custom_welcome_email",
            Channel: "Email",
            Subject: "Welcome to {{CompanyName}} — Your Workspace Is Ready!",
            Body: RealisticHtmlBody,
            Language: "en",
            IsActive: true,
            Description: "Custom tenant welcome email template with full HTML layout.",
            PlaceholderSchema: @"[{""key"":""Name"",""type"":""text"",""required"":true,""sample"":""Ahmed""},{""key"":""CompanyName"",""type"":""text"",""required"":true,""sample"":""Al-Ahly SC""}]",
            DesignVariables: PlatformDefaultDesignVariables,
            Category: "Transactional",
            Tags: "welcome,onboarding,tenant"
        );

        var result = validator.Validate(command);

        result.IsValid.Should().BeTrue();
        result.Errors.Should().BeEmpty();
    }

    [Fact]
    public void UpdateValidator_AcceptsRealisticHtmlBodyAndDefaultDesignVariablesOver200Chars()
    {
        var validator = new UpdateMessageTemplateCommandValidator();
        var command = new UpdateMessageTemplateCommand(
            Id: "enc-template-id",
            Subject: "Updated Welcome to {{CompanyName}}",
            Body: RealisticHtmlBody,
            IsActive: true,
            Description: "Updated tenant welcome email template.",
            PlaceholderSchema: @"[{""key"":""Name"",""type"":""text"",""required"":true,""sample"":""Ahmed""}]",
            DesignVariables: PlatformDefaultDesignVariables,
            Category: "Transactional",
            Tags: "welcome,onboarding"
        );

        var result = validator.Validate(command);

        result.IsValid.Should().BeTrue();
        result.Errors.Should().BeEmpty();
    }

    [Fact]
    public void CreateAndUpdateValidators_RejectOverLimitFieldsCleanly()
    {
        var createValidator = new CreateMessageTemplateCommandValidator();
        var overLimitCreate = new CreateMessageTemplateCommand(
            Key: new string('k', 101),
            Channel: new string('c', 51),
            Subject: new string('s', 501),
            Body: new string('b', 50001),
            Language: new string('l', 11),
            IsActive: true,
            Description: new string('d', 501),
            PlaceholderSchema: new string('p', 4001),
            DesignVariables: new string('v', 2001),
            Category: new string('g', 51),
            Tags: new string('t', 501)
        );

        var createResult = createValidator.Validate(overLimitCreate);
        createResult.IsValid.Should().BeFalse();
        createResult
            .Errors.Select(e => e.PropertyName)
            .Should()
            .Contain([
                nameof(CreateMessageTemplateCommand.Key),
                nameof(CreateMessageTemplateCommand.Channel),
                nameof(CreateMessageTemplateCommand.Subject),
                nameof(CreateMessageTemplateCommand.Body),
                nameof(CreateMessageTemplateCommand.Language),
                nameof(CreateMessageTemplateCommand.Description),
                nameof(CreateMessageTemplateCommand.PlaceholderSchema),
                nameof(CreateMessageTemplateCommand.DesignVariables),
                nameof(CreateMessageTemplateCommand.Category),
                nameof(CreateMessageTemplateCommand.Tags),
            ]);

        var updateValidator = new UpdateMessageTemplateCommandValidator();
        var overLimitUpdate = new UpdateMessageTemplateCommand(
            Id: "enc-id",
            Subject: new string('s', 501),
            Body: new string('b', 50001),
            IsActive: true,
            Description: new string('d', 501),
            PlaceholderSchema: new string('p', 4001),
            DesignVariables: new string('v', 2001),
            Category: new string('g', 51),
            Tags: new string('t', 501)
        );

        var updateResult = updateValidator.Validate(overLimitUpdate);
        updateResult.IsValid.Should().BeFalse();
        updateResult
            .Errors.Select(e => e.PropertyName)
            .Should()
            .Contain([
                nameof(UpdateMessageTemplateCommand.Subject),
                nameof(UpdateMessageTemplateCommand.Body),
                nameof(UpdateMessageTemplateCommand.Description),
                nameof(UpdateMessageTemplateCommand.PlaceholderSchema),
                nameof(UpdateMessageTemplateCommand.DesignVariables),
                nameof(UpdateMessageTemplateCommand.Category),
                nameof(UpdateMessageTemplateCommand.Tags),
            ]);
    }
}
