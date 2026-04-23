using Core.Application.Localization;
using Core.Domain.Entities;
using FluentValidation;

namespace Core.Application.Features.MessageTemplates.Commands;

/// <summary>
/// Validates CreateMessageTemplateCommand — key format, channel enum, JSON validity for
/// placeholderSchema/designVariables, language constraints, body requirements.
/// </summary>
public sealed class CreateMessageTemplateCommandValidator
    : AbstractValidator<CreateMessageTemplateCommand>
{
    public CreateMessageTemplateCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.Key)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = "key" }])
            .MaximumLength(100)
            .Matches("^[a-z0-9_-]+$")
            .WithMessage(
                "Template key must be lowercase alphanumeric with hyphens or underscores only."
            );

        RuleFor(x => x.Channel)
            .NotEmpty()
            .Must(c => Enum.TryParse<MessageChannel>(c, true, out _))
            .WithMessage("Invalid channel. Must be 'Email', 'SMS', or 'Push'.");

        RuleFor(x => x.Body)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = "body" }])
            .MaximumLength(50_000)
            .WithMessage(l["validation.maxLength", new { field = "body", max = 50_000 }]);

        RuleFor(x => x.Subject).MaximumLength(500).When(x => x.Subject != null);

        RuleFor(x => x.Language)
            .NotEmpty()
            .Must(lang => lang is "en" or "ar")
            .WithMessage("Language must be 'en' or 'ar'.");

        RuleFor(x => x.Description).MaximumLength(500).When(x => x.Description != null);

        RuleFor(x => x.PlaceholderSchema)
            .MaximumLength(4000)
            .When(x => x.PlaceholderSchema != null)
            .Must(BeValidJson)
            .When(x => !string.IsNullOrWhiteSpace(x.PlaceholderSchema))
            .WithMessage("PlaceholderSchema must be valid JSON.");

        RuleFor(x => x.DesignVariables)
            .MaximumLength(2000)
            .When(x => x.DesignVariables != null)
            .Must(BeValidJson)
            .When(x => !string.IsNullOrWhiteSpace(x.DesignVariables))
            .WithMessage("DesignVariables must be valid JSON.");

        RuleFor(x => x.Category).MaximumLength(50).When(x => x.Category != null);

        RuleFor(x => x.Tags).MaximumLength(500).When(x => x.Tags != null);
    }

    private static bool BeValidJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return true;
        try
        {
            System.Text.Json.JsonDocument.Parse(json);
            return true;
        }
        catch (System.Text.Json.JsonException)
        {
            return false;
        }
    }
}
