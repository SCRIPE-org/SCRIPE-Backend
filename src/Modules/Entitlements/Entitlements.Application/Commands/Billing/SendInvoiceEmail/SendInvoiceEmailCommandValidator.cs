using FluentValidation;

namespace Entitlements.Application.Commands.Billing.SendInvoiceEmail;

/// <summary>
/// Validator for SendInvoiceEmailCommandValidator.
/// </summary>
public sealed class SendInvoiceEmailCommandValidator : AbstractValidator<SendInvoiceEmailCommand>
{
    public SendInvoiceEmailCommandValidator()
    {
            RuleFor(v => v.InvoiceId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.null).NotNull();
        }
}
