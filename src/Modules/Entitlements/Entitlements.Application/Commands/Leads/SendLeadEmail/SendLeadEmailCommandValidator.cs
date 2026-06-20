using FluentValidation;

namespace Entitlements.Application.Commands.Leads.SendLeadEmail;

/// <summary>
/// FluentValidation rules for SendLeadEmailCommand.
/// Ensures the email subject and body meet content requirements.
/// </summary>
public sealed class SendLeadEmailCommandValidator : AbstractValidator<SendLeadEmailCommand>
{
    public SendLeadEmailCommandValidator()
    {
        RuleFor(x => x.LeadId)
            .NotEmpty().WithMessage("Lead ID is required.");

        RuleFor(x => x.Subject)
            .NotEmpty().WithMessage("Subject is required.")
            .MaximumLength(500).WithMessage("Subject must not exceed 500 characters.");

        RuleFor(x => x.BodyHtml)
            .NotEmpty().WithMessage("Email body is required.")
            .MinimumLength(10).WithMessage("Email body must be at least 10 characters.");
    }
}
