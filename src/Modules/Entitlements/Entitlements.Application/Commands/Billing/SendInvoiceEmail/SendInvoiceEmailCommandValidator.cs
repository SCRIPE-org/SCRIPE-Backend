using FluentValidation;

namespace Entitlements.Application.Commands.Billing.SendInvoiceEmail;

/// <summary>
/// Validator for SendInvoiceEmailCommand.
/// </summary>
public sealed class SendInvoiceEmailCommandValidator : AbstractValidator<SendInvoiceEmailCommand>
{
    public SendInvoiceEmailCommandValidator()
    {
            RuleFor(v => v.InvoiceId).NotEmpty();
            RuleFor(v => v.OverrideEmail).MaximumLength(200).When(v => v.OverrideEmail != null);
    }
}
