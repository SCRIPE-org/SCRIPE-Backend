using FluentValidation;

namespace Finance.Application.Commands;

/// <summary>
/// Validator for IssuePaymentReceiptCommandValidator.
/// </summary>
public sealed class IssuePaymentReceiptCommandValidator : AbstractValidator<IssuePaymentReceiptCommand>
{
    public IssuePaymentReceiptCommandValidator()
    {
            RuleFor(v => v.PaymentId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.IdempotencyKey).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Notes).MaximumLength(200);
        }
}
