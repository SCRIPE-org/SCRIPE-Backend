using Core.Application.Localization;
using FluentValidation;

namespace Core.Application.Features.MessageTemplates.Commands;

/// <summary>
/// Validator for UpdateMessageTemplateCommand.
/// </summary>
public sealed class UpdateMessageTemplateCommandValidator : AbstractValidator<UpdateMessageTemplateCommand>
{
    public UpdateMessageTemplateCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.Subject).MaximumLength(200).When(v => v.Subject != null);
            RuleFor(v => v.Body).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(2000).When(v => v.Description != null);
            RuleFor(v => v.PlaceholderSchema).MaximumLength(200).When(v => v.PlaceholderSchema != null);
            RuleFor(v => v.DesignVariables).MaximumLength(200).When(v => v.DesignVariables != null);
            RuleFor(v => v.Category).MaximumLength(200).When(v => v.Category != null);
            RuleFor(v => v.Tags).MaximumLength(200).When(v => v.Tags != null);
    }
}
