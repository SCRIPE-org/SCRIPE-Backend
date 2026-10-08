using FluentValidation;

namespace Core.Application.Features.MessageTemplates.Commands;

/// <summary>
/// Validator for DeleteMessageTemplateCommandValidator.
/// </summary>
public sealed class DeleteMessageTemplateCommandValidator : AbstractValidator<DeleteMessageTemplateCommand>
{
    public DeleteMessageTemplateCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
        }
}
