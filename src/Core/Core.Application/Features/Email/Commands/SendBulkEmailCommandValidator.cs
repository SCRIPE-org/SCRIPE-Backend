using Core.Application.Localization;
using FluentValidation;

namespace Core.Application.Features.Email.Commands;

/// <summary>
/// Validates SendBulkEmailCommand — per-address format, recipient/CC/BCC caps, subject and
/// body length limits. Until this existed the bulk path accepted an unbounded, unvalidated
/// recipient list and an unbounded body, copied once per recipient into SentEmailLog.
/// </summary>
public sealed class SendBulkEmailCommandValidator : AbstractValidator<SendBulkEmailCommand>
{
    private const int MaxRecipients = 500;
    private const int MaxCopyRecipients = 50;

    public SendBulkEmailCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.RecipientEmails)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = "recipientEmails" }])
            .Must(r => r == null || r.Count <= MaxRecipients)
            .WithMessage($"Maximum {MaxRecipients} recipients per bulk send.");

        RuleForEach(x => x.RecipientEmails)
            .Must(IsSendableAddress)
            .WithMessage(l["validation.invalidEmail"])
            .MaximumLength(200);

        RuleFor(x => x.Subject)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = "subject" }])
            .MaximumLength(500)
            .WithMessage(l["validation.maxLength", new { field = "subject", max = 500 }]);

        RuleFor(x => x.Body)
            .MaximumLength(100_000)
            .WithMessage(l["validation.maxLength", new { field = "body", max = 100_000 }]);

        RuleFor(x => x.SignatureHtml)
            .MaximumLength(10_000)
            .When(x => x.SignatureHtml != null);

        RuleFor(x => x.ScheduledAt)
            .Must(d => d == null || d > DateTime.UtcNow.AddMinutes(-1))
            .WithMessage("Scheduled time must be in the future.");

        RuleFor(x => x.Cc)
            .Must(cc => cc == null || cc.All(IsSendableAddress))
            .WithMessage("One or more CC email addresses are invalid.")
            .Must(cc => cc == null || cc.Count <= MaxCopyRecipients)
            .WithMessage($"Maximum {MaxCopyRecipients} CC recipients allowed.");

        RuleFor(x => x.Bcc)
            .Must(bcc => bcc == null || bcc.All(IsSendableAddress))
            .WithMessage("One or more BCC email addresses are invalid.")
            .Must(bcc => bcc == null || bcc.Count <= MaxCopyRecipients)
            .WithMessage($"Maximum {MaxCopyRecipients} BCC recipients allowed.");
    }

    /// <summary>
    /// A single well-formed address that cannot fan out when handed to the sender.
    /// </summary>
    private static bool IsSendableAddress(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
            return false;

        // MailAddressCollection.Add(string) parses a comma-separated list, so one entry
        // containing a comma silently expands into N deliveries while SentEmailLog records
        // the single original string. Reject the comma before it reaches the sender.
        if (email.Contains(','))
            return false;

        try
        {
            var addr = new System.Net.Mail.MailAddress(email);
            return addr.Address == email;
        }
        catch
        {
            return false;
        }
    }
}
