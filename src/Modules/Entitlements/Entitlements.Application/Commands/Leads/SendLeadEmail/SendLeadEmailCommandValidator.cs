using FluentValidation;

namespace Entitlements.Application.Commands.Leads.SendLeadEmail;

/// <summary>
/// Validator for SendLeadEmailCommand.
/// </summary>
public sealed class SendLeadEmailCommandValidator : AbstractValidator<SendLeadEmailCommand>
{
    public SendLeadEmailCommandValidator()
    {
            // Specific rules were not generated
    }
}
