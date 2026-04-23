using Core.Application.Localization;
using FluentValidation;

namespace Core.Application.Features.MessageTemplates.Commands;

/// <summary>
/// Validates UpdateMessageTemplateCommand — body required, JSON format for schema/design,
/// length limits. Key/Channel/Language are immutable so not validated here.
/// </summary>
public sealed class UpdateMessageTemplateCommandValidator
    : AbstractValidator<UpdateMessageTemplateCommand>
{
    public UpdateMessageTemplateCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage(l["validation.required", new { field = "id" }]);

        RuleFor(x => x.Body)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = "body" }])
            .MaximumLength(50_000)
            .WithMessage(l["validation.maxLength", new { field = "body", max = 50_000 }]);

        RuleFor(x => x.Subject).MaximumLength(500).When(x => x.Subject != null);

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
