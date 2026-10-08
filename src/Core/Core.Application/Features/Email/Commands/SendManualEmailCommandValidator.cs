using Core.Application.Localization;
using Core.Domain.Entities;
using FluentValidation;

namespace Core.Application.Features.Email.Commands;

/// <summary>
/// Validator for SendManualEmailCommand.
/// </summary>
public sealed class SendManualEmailCommandValidator : AbstractValidator<SendManualEmailCommand>
{
    public SendManualEmailCommandValidator()
    {
            RuleFor(v => v.RecipientType).NotEmpty().MaximumLength(200);
            RuleFor(v => v.RecipientEmail).NotEmpty().MaximumLength(200);
            RuleFor(v => v.TemplateKey).MaximumLength(200).When(v => v.TemplateKey != null);
            RuleFor(v => v.Subject).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Body).NotEmpty().MaximumLength(200);
            RuleFor(v => v.TemplatePlaceholders).NotEmpty().When(v => v.TemplatePlaceholders != null);
    }
}
