using FluentValidation;

namespace Core.Application.Features.MessageTemplates.Commands;

/// <summary>
/// Validator for PublishMessageTemplateCommandValidator.
/// </summary>
public sealed class PublishMessageTemplateCommandValidator : AbstractValidator<PublishMessageTemplateCommand>
{
    public PublishMessageTemplateCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
        }
}
