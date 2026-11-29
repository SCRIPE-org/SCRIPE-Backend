using FluentValidation;

namespace Core.Application.Features.Email.Commands;

/// <summary>
/// Validator for <see cref="SendBulkEmailCommand"/>.
/// </summary>
public sealed class SendBulkEmailCommandValidator : AbstractValidator<SendBulkEmailCommand>
{
    private const int MaxBodyLength = 500_000;
    private const int MaxSignatureLength = 50_000;
    private const int MaxCcBccRecipients = 50;

    public SendBulkEmailCommandValidator()
    {
        RuleFor(v => v.RecipientEmails)
            .NotEmpty()
            .Must(list => list != null && list.Count <= 500)
            .WithMessage("Maximum 500 recipients per bulk send.");
        RuleForEach(v => v.RecipientEmails)
            .NotEmpty()
            .MaximumLength(200)
            .EmailAddress()
            .Must(BeSingleAddress)
            .WithMessage("Each recipient must be a single valid email address.");

        RuleFor(v => v.Subject).NotEmpty().MaximumLength(500);
        RuleFor(v => v.Body)
            .NotEmpty()
            .When(v => string.IsNullOrWhiteSpace(v.TemplateKey));
        RuleFor(v => v.Body).MaximumLength(MaxBodyLength).When(v => v.Body != null);
        RuleFor(v => v.TemplateKey).MaximumLength(100).When(v => v.TemplateKey != null);
        RuleFor(v => v.TemplateLanguage).MaximumLength(10).When(v => v.TemplateLanguage != null);
        RuleFor(v => v.SignatureHtml)
            .MaximumLength(MaxSignatureLength)
            .When(v => v.SignatureHtml != null);

        RuleFor(v => v.Cc)
            .Must(list => list!.Count <= MaxCcBccRecipients)
            .WithMessage($"Maximum {MaxCcBccRecipients} CC recipients allowed.")
            .When(v => v.Cc != null);
        RuleForEach(v => v.Cc)
            .NotEmpty()
            .MaximumLength(200)
            .EmailAddress()
            .Must(BeSingleAddress)
            .WithMessage("Each CC address must be a single valid email address.")
            .When(v => v.Cc != null);

        RuleFor(v => v.Bcc)
            .Must(list => list!.Count <= MaxCcBccRecipients)
            .WithMessage($"Maximum {MaxCcBccRecipients} BCC recipients allowed.")
            .When(v => v.Bcc != null);
        RuleForEach(v => v.Bcc)
            .NotEmpty()
            .MaximumLength(200)
            .EmailAddress()
            .Must(BeSingleAddress)
            .WithMessage("Each BCC address must be a single valid email address.")
            .When(v => v.Bcc != null);
    }

    private static bool BeSingleAddress(string? email) =>
        !string.IsNullOrWhiteSpace(email)
        && !email.Contains(',')
        && !email.Contains(';')
        && !email.Any(char.IsControl);
}
