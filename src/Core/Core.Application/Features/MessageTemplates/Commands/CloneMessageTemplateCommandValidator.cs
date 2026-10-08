using FluentValidation;

namespace Core.Application.Features.MessageTemplates.Commands;

/// <summary>
/// Validator for CloneMessageTemplateCommandValidator.
/// </summary>
public sealed class CloneMessageTemplateCommandValidator : AbstractValidator<CloneMessageTemplateCommand>
{
    public CloneMessageTemplateCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.NewKeySuffix).MaximumLength(200);
        }
}
