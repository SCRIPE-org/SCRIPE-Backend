using Core.Application.Localization;
using Core.Domain.Entities;
using FluentValidation;

namespace Core.Application.Features.MessageTemplates.Commands;

/// <summary>
/// Validator for CreateMessageTemplateCommand.
/// </summary>
public sealed class CreateMessageTemplateCommandValidator : AbstractValidator<CreateMessageTemplateCommand>
{
    public CreateMessageTemplateCommandValidator()
    {
            RuleFor(v => v.Key).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Channel).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Subject).MaximumLength(200).When(v => v.Subject != null);
            RuleFor(v => v.Body).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Language).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(2000).When(v => v.Description != null);
            RuleFor(v => v.PlaceholderSchema).MaximumLength(200).When(v => v.PlaceholderSchema != null);
            RuleFor(v => v.DesignVariables).MaximumLength(200).When(v => v.DesignVariables != null);
            RuleFor(v => v.Category).MaximumLength(200).When(v => v.Category != null);
            RuleFor(v => v.Tags).MaximumLength(200).When(v => v.Tags != null);
    }
}
