using FluentValidation;

namespace Core.Application.Features.MessageTemplates.Commands;

/// <summary>
/// Validator for DeleteMessageTemplateCommand.
/// </summary>
public sealed class DeleteMessageTemplateCommandValidator : AbstractValidator<DeleteMessageTemplateCommand>
{
    public DeleteMessageTemplateCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
    }
}
