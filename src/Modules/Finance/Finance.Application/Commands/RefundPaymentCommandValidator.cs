using FluentValidation;

namespace Finance.Application.Commands;

/// <summary>
/// Validator for RefundPaymentCommand.
/// </summary>
public sealed class RefundPaymentCommandValidator : AbstractValidator<RefundPaymentCommand>
{
    public RefundPaymentCommandValidator()
    {
            RuleFor(v => v.PaymentId).NotEmpty();
            RuleFor(v => v.InvoiceId).NotEmpty();
            RuleFor(v => v.IdempotencyKey).NotEmpty();
            RuleFor(v => v.Reason).NotEmpty().MaximumLength(200);
            RuleFor(v => v.ExternalReference).MaximumLength(200).When(v => v.ExternalReference != null);
    }
}
