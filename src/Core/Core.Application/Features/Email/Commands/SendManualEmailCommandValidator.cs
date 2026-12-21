using Core.Application.Emails;
using Core.Application.Localization;
using FluentValidation;

namespace Core.Application.Features.Email.Commands;

/// <summary>
/// Validator for <see cref="SendManualEmailCommand"/>.
/// </summary>
public sealed class SendManualEmailCommandValidator : AbstractValidator<SendManualEmailCommand>
{
    private const int MaxBodyLength = 500_000;
    private const int MaxSignatureLength = 50_000;
    private const int MaxCcBccRecipients = 50;

    public SendManualEmailCommandValidator(ILocalizer? localizer = null)
    {
        RuleFor(v => v.RecipientType)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .MaximumLength(100)
            .Must(value => ManualEmailRecipientTypes.TryParse(value, out _))
            .WithMessage(_ =>
                localizer?["email.invalidRecipientType"] ?? "Invalid recipient type."
            );
        RuleFor(v => v.RecipientEmail)
            .NotEmpty()
            .MaximumLength(200)
            .EmailAddress()
            .Must(BeSingleAddress)
            .WithMessage("Recipient email must be a single valid email address.");

        RuleFor(v => v.TemplateKey).MaximumLength(100).When(v => v.TemplateKey != null);
        RuleFor(v => v.TemplateLanguage).MaximumLength(10).When(v => v.TemplateLanguage != null);
        RuleFor(v => v.Subject).NotEmpty().MaximumLength(500);
        RuleFor(v => v.Body).NotEmpty().When(v => string.IsNullOrWhiteSpace(v.TemplateKey));
        RuleFor(v => v.Body).MaximumLength(MaxBodyLength).When(v => v.Body != null);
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

        RuleFor(v => v.Attachments)
            .Must(list => list!.Count <= EmailAttachmentPathPolicy.MaxAttachmentsPerEmail)
            .WithMessage(
                $"Maximum {EmailAttachmentPathPolicy.MaxAttachmentsPerEmail} attachments allowed."
            )
            .When(v => v.Attachments != null);
        RuleForEach(v => v.Attachments)
            .Must(url => EmailAttachmentPathPolicy.TryNormalizeAttachmentUrl(url, out _, out _))
            .WithMessage("Each attachment must reference a valid uploaded email attachment.")
            .When(v => v.Attachments != null);
    }

    private static bool BeSingleAddress(string? email) =>
        !string.IsNullOrWhiteSpace(email)
        && !email.Contains(',')
        && !email.Contains(';')
        && !email.Any(char.IsControl);
}
