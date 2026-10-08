using FluentValidation;

namespace Finance.Application.Commands;

/// <summary>
/// Validator for AllocatePaymentCommand.
/// </summary>
public sealed class AllocatePaymentCommandValidator : AbstractValidator<AllocatePaymentCommand>
{
    public AllocatePaymentCommandValidator()
    {
            RuleFor(v => v.PaymentId).NotEmpty();
            RuleFor(v => v.InvoiceId).NotEmpty();
            RuleFor(v => v.IdempotencyKey).NotEmpty();
    }
}
