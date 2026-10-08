using FluentValidation;

namespace Entitlements.Application.Commands.Commissions.RetryCommissionInvoiceCharge;

/// <summary>
/// Validator for RetryCommissionInvoiceChargeCommandValidator.
/// </summary>
public sealed class RetryCommissionInvoiceChargeCommandValidator : AbstractValidator<RetryCommissionInvoiceChargeCommand>
{
    public RetryCommissionInvoiceChargeCommandValidator()
    {
            RuleFor(v => v.InvoiceId).NotEmpty().MaximumLength(200);
        }
}
