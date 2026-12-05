using FluentValidation;

namespace Core.Application.Features.MessageTemplates.Commands;

/// <summary>
/// Validator for <see cref="CreateMessageTemplateCommand"/> aligned with
/// <see cref="Core.Domain.Entities.MessageTemplate"/> entity length constraints.
/// </summary>
public sealed class CreateMessageTemplateCommandValidator
    : AbstractValidator<CreateMessageTemplateCommand>
{
    public CreateMessageTemplateCommandValidator()
    {
        RuleFor(v => v.Key).NotEmpty().MaximumLength(100);
        RuleFor(v => v.Channel).NotEmpty().MaximumLength(50);
        RuleFor(v => v.Subject).MaximumLength(500).When(v => v.Subject != null);
        RuleFor(v => v.Body).NotEmpty().MaximumLength(50000);
        RuleFor(v => v.Language).NotEmpty().MaximumLength(10);
        RuleFor(v => v.Description).MaximumLength(500).When(v => v.Description != null);
        RuleFor(v => v.PlaceholderSchema)
            .MaximumLength(4000)
            .When(v => v.PlaceholderSchema != null);
        RuleFor(v => v.DesignVariables).MaximumLength(2000).When(v => v.DesignVariables != null);
        RuleFor(v => v.Category).MaximumLength(50).When(v => v.Category != null);
        RuleFor(v => v.Tags).MaximumLength(500).When(v => v.Tags != null);
    }
}
