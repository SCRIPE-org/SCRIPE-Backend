using FluentValidation;

namespace Core.Application.Features.MessageTemplates.Commands;

/// <summary>
/// Validator for ArchiveMessageTemplateCommandValidator.
/// </summary>
public sealed class ArchiveMessageTemplateCommandValidator : AbstractValidator<ArchiveMessageTemplateCommand>
{
    public ArchiveMessageTemplateCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
        }
}
