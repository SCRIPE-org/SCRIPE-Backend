using FluentValidation;

namespace Finance.Application.Commands;

/// <summary>
/// Validator for AllocatePaymentCommandValidator.
/// </summary>
public sealed class AllocatePaymentCommandValidator : AbstractValidator<AllocatePaymentCommand>
{
    public AllocatePaymentCommandValidator()
    {
            RuleFor(v => v.PaymentId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.InvoiceId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Amount).NotEmpty();
            RuleFor(v => v.IdempotencyKey).NotEmpty().MaximumLength(200);
        }
}
