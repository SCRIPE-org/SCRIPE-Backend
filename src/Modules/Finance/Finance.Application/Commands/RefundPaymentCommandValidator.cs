using FluentValidation;

namespace Finance.Application.Commands;

/// <summary>
/// Validator for RefundPaymentCommandValidator.
/// </summary>
public sealed class RefundPaymentCommandValidator : AbstractValidator<RefundPaymentCommand>
{
    public RefundPaymentCommandValidator()
    {
            RuleFor(v => v.PaymentId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.InvoiceId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Amount).NotEmpty();
            RuleFor(v => v.IdempotencyKey).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Reason).NotEmpty().MaximumLength(200);
            RuleFor(v => v.ExternalReference).MaximumLength(200);
        }
}
