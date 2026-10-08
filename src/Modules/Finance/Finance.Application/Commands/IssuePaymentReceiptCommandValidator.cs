using FluentValidation;

namespace Finance.Application.Commands;

/// <summary>
/// Validator for IssuePaymentReceiptCommand.
/// </summary>
public sealed class IssuePaymentReceiptCommandValidator : AbstractValidator<IssuePaymentReceiptCommand>
{
    public IssuePaymentReceiptCommandValidator()
    {
            RuleFor(v => v.PaymentId).NotEmpty();
            RuleFor(v => v.IdempotencyKey).NotEmpty();
            RuleFor(v => v.Notes).MaximumLength(2000).When(v => v.Notes != null);
    }
}
