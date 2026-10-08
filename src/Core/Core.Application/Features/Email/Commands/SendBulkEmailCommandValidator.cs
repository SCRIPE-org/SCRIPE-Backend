using Core.Application.Localization;
using FluentValidation;

namespace Core.Application.Features.Email.Commands;

/// <summary>
/// Validator for SendBulkEmailCommand.
/// </summary>
public sealed class SendBulkEmailCommandValidator : AbstractValidator<SendBulkEmailCommand>
{
    public SendBulkEmailCommandValidator()
    {
            RuleFor(v => v.RecipientEmails).NotEmpty();
            RuleFor(v => v.Subject).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Body).NotEmpty().MaximumLength(200);
            RuleFor(v => v.TemplateKey).MaximumLength(200).When(v => v.TemplateKey != null);
            RuleFor(v => v.TemplatePlaceholders).NotEmpty().When(v => v.TemplatePlaceholders != null);
            RuleFor(v => v.Cc).NotEmpty().When(v => v.Cc != null);
            RuleFor(v => v.Bcc).NotEmpty().When(v => v.Bcc != null);
            RuleFor(v => v.SignatureHtml).MaximumLength(200).When(v => v.SignatureHtml != null);
    }
}
