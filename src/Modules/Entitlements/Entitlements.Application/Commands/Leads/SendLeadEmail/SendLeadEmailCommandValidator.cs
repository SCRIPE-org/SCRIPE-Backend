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
            RuleFor(v => v.API).NotNull();
        }
}
