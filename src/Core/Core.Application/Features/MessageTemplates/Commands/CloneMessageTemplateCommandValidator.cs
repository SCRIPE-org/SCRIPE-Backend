using FluentValidation;

namespace Core.Application.Features.MessageTemplates.Commands;

/// <summary>
/// Validator for CloneMessageTemplateCommand.
/// </summary>
public sealed class CloneMessageTemplateCommandValidator : AbstractValidator<CloneMessageTemplateCommand>
{
    public CloneMessageTemplateCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.NewKeySuffix).MaximumLength(200).When(v => v.NewKeySuffix != null);
    }
}
