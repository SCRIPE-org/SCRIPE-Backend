using Core.Application.Localization;
using Core.Domain.Entities;
using FluentValidation;

namespace Core.Application.Features.Email.Commands;

/// <summary>
/// Validates SendManualEmailCommand — email format, length limits, schedule validation,
/// attachment limits, CC/BCC format validation.
/// </summary>
public sealed class SendManualEmailCommandValidator : AbstractValidator<SendManualEmailCommand>
{
    public SendManualEmailCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.RecipientEmail)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = "recipientEmail" }])
            .EmailAddress()
            .WithMessage(l["validation.invalidEmail"])
            .MaximumLength(200);

        RuleFor(x => x.Subject)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = "subject" }])
            .MaximumLength(500)
            .WithMessage(l["validation.maxLength", new { field = "subject", max = 500 }]);

        RuleFor(x => x.Body)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = "body" }])
            .MaximumLength(100_000)
            .WithMessage(l["validation.maxLength", new { field = "body", max = 100_000 }]);

        RuleFor(x => x.RecipientType)
            .NotEmpty()
            .Must(t => Enum.TryParse<RecipientType>(t, true, out _))
            .WithMessage(l["email.invalidRecipientType"]);

        RuleFor(x => x.ScheduledAt)
            .Must(d => d == null || d > DateTime.UtcNow.AddMinutes(-1))
            .WithMessage("Scheduled time must be in the future.");

        RuleFor(x => x.Attachments)
            .Must(a => a == null || a.Count <= 10)
            .WithMessage("Maximum 10 attachments allowed.");

        RuleFor(x => x.SignatureHtml)
            .MaximumLength(10_000)
            .When(x => x.SignatureHtml != null);

        // CC validation
        RuleFor(x => x.Cc)
            .Must(cc => cc == null || cc.All(IsValidEmail))
            .WithMessage("One or more CC email addresses are invalid.")
            .Must(cc => cc == null || cc.Count <= 50)
            .WithMessage("Maximum 50 CC recipients allowed.");

        // BCC validation
        RuleFor(x => x.Bcc)
            .Must(bcc => bcc == null || bcc.All(IsValidEmail))
            .WithMessage("One or more BCC email addresses are invalid.")
            .Must(bcc => bcc == null || bcc.Count <= 50)
            .WithMessage("Maximum 50 BCC recipients allowed.");
    }

    private static bool IsValidEmail(string email)
    {
        try
        {
            var addr = new System.Net.Mail.MailAddress(email);
            return addr.Address == email;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
